using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using AutoSpan;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

public sealed class AsyncTracingTests
{
    private const string ConsumerAssembly = "AsyncTracingConsumer";
    private static readonly Lazy<Func<string, Task<int>, Action<Activity?>, string, string, Task>> Call =
        new(CompileConsumer);

    [Theory]
    [InlineData("RunTask", false)]
    [InlineData("RunTaskOfInt", false)]
    [InlineData("RunValueTask", false)]
    [InlineData("RunValueTaskOfInt", false)]
    [InlineData("RunTask", true)]
    [InlineData("RunTaskOfInt", true)]
    [InlineData("RunValueTask", true)]
    [InlineData("RunValueTaskOfInt", true)]
    public async Task KeepsChildSpanActiveAndPreservesFailureOrCancellation(string method, bool cancel)
    {
        const string visible = "allowed-span-value";
        const string privateArgument = "private-argument";
        var failure = new InvalidOperationException("private-exception-message");
        using var cancellation = new CancellationTokenSource();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new ConcurrentQueue<Activity>();
        var observed = new ConcurrentQueue<Activity?>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == ConsumerAssembly,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Enqueue
        };
        ActivitySource.AddActivityListener(listener);

        using var parent = new Activity("caller").SetIdFormat(ActivityIdFormat.W3C).Start();
        Task operation = Call.Value(method, gate.Task, observed.Enqueue, visible, privateArgument);

        try
        {
            Assert.False(operation.IsCompleted);
            Assert.Empty(stopped);
            Assert.Same(parent, Activity.Current);
            var active = Assert.IsType<Activity>(Assert.Single(observed));
            Assert.Equal(parent.TraceId, active.TraceId);
            Assert.Equal(parent.SpanId, active.ParentSpanId);
        }
        finally
        {
            if (cancel)
            {
                cancellation.Cancel();
                gate.SetCanceled(cancellation.Token);
            }
            else
            {
                gate.SetException(failure);
            }
        }

        Exception error;
        if (cancel)
        {
            var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => operation.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Equal(cancellation.Token, canceled.CancellationToken);
            Assert.True(operation.IsCanceled);
            error = canceled;
        }
        else
        {
            error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => operation.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Same(failure, error);
            Assert.True(operation.IsFaulted);
        }

        Assert.Same(parent, Activity.Current);
        var span = Assert.Single(stopped);
        Assert.Equal($"IAsyncService.{method}", span.OperationName);
        Assert.Collection(observed,
            before => Assert.Same(span, before),
            after => Assert.Same(span, after));
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.Null(span.StatusDescription);
        Assert.Collection(span.TagObjects.OrderBy(tag => tag.Key, StringComparer.Ordinal),
            tag =>
            {
                Assert.Equal("error.type", tag.Key);
                Assert.Equal(error.GetType().FullName, tag.Value);
            },
            tag =>
            {
                Assert.Equal("visible", tag.Key);
                Assert.Equal(visible, tag.Value);
            });
        Assert.Empty(span.Events);
    }

    private static Func<string, Task<int>, Action<Activity?>, string, string, Task> CompileConsumer()
    {
        const string source = """
            #nullable enable
            using AutoSpan;
            using System;
            using System.Diagnostics;
            using System.Threading.Tasks;

            [Traced]
            public interface IAsyncService
            {
                Task RunTask([SpanTag("visible")] string visible, string privateArgument);
                Task<int> RunTaskOfInt([SpanTag("visible")] string visible, string privateArgument);
                ValueTask RunValueTask([SpanTag("visible")] string visible, string privateArgument);
                ValueTask<int> RunValueTaskOfInt([SpanTag("visible")] string visible, string privateArgument);
            }

            public sealed class AsyncService : IAsyncService
            {
                private readonly Task<int> _gate;
                private readonly Action<Activity?> _observe;

                public AsyncService(Task<int> gate, Action<Activity?> observe)
                {
                    _gate = gate;
                    _observe = observe;
                }

                public Task RunTask(string visible, string privateArgument) => ObserveAsync();
                public Task<int> RunTaskOfInt(string visible, string privateArgument) => ObserveAsync();
                public ValueTask RunValueTask(string visible, string privateArgument) => new ValueTask(ObserveAsync());
                public ValueTask<int> RunValueTaskOfInt(string visible, string privateArgument) => new ValueTask<int>(ObserveAsync());

                private async Task<int> ObserveAsync()
                {
                    _observe(Activity.Current);
                    try
                    {
                        return await _gate.ConfigureAwait(false);
                    }
                    finally
                    {
                        _observe(Activity.Current);
                    }
                }
            }

            public static class Consumer
            {
                public static Task Run(string method, Task<int> gate, Action<Activity?> observe, string visible, string privateArgument)
                {
                    var service = new TracedAsyncService(new AsyncService(gate, observe));
                    return method switch
                    {
                        nameof(IAsyncService.RunTask) => service.RunTask(visible, privateArgument),
                        nameof(IAsyncService.RunTaskOfInt) => service.RunTaskOfInt(visible, privateArgument),
                        nameof(IAsyncService.RunValueTask) => service.RunValueTask(visible, privateArgument).AsTask(),
                        nameof(IAsyncService.RunValueTaskOfInt) => service.RunValueTaskOfInt(visible, privateArgument).AsTask(),
                        _ => throw new ArgumentOutOfRangeException(nameof(method))
                    };
                }
            }
            """;

        var options = new CSharpParseOptions(LanguageVersion.CSharp8);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(ConsumerAssembly,
            new[] { CSharpSyntaxTree.ParseText(source, options) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, generalDiagnosticOption: ReportDiagnostic.Error));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        using var stream = new MemoryStream();
        var result = output.Emit(stream);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        var assembly = Assembly.Load(stream.ToArray());
        return assembly.GetType("Consumer")!.GetMethod("Run")!
            .CreateDelegate<Func<string, Task<int>, Action<Activity?>, string, string, Task>>();
    }
}
