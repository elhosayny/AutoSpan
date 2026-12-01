using System.Collections.Concurrent;
using System.Diagnostics;
using AutoSpan;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

public sealed class DecoratorMethodCollisionTests
{
    [Fact]
    public void CollisionForwardsAndTracesThroughInterface()
    {
        var stopped = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == typeof(ICollisionService).Assembly.GetName().Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Add
        };
        ActivitySource.AddActivityListener(listener);
        ICollisionService service = new TracedCollisionService(new CollisionService());

        Assert.Equal("private value", service.TracedCollisionService(42, "private value"));

        var activity = Assert.Single(stopped, item => item.OperationName == "ICollisionService.TracedCollisionService");
        Assert.Equal(42, activity.GetTagItem("count"));
        Assert.DoesNotContain(activity.TagObjects, tag => Equals(tag.Value, "private value"));
    }

    [Fact]
    public void CollidingOverloadsAndConstraintsCompileInCSharp8()
    {
        const string source = """
            #nullable enable
            using AutoSpan;
            using System.Threading.Tasks;
            [Traced] public interface IExample
            {
                void TracedExample();
                T TracedExample<T>(T value) where T : class;
                Task<T> TracedExample<T>(int count, T value) where T : class, new();
                T? TracedExample<T>(T? value, int count) where T : class;
                T? TracedExample<T>(T? value, long count) where T : struct;
                T TracedExample<T>(T value, byte count) where T : unmanaged;
                T TracedExample<T>(T value, short count) where T : notnull;
                T TracedExample<T>(T value, double count) where T : class?;
            }
            """;
        var options = new CSharpParseOptions(LanguageVersion.CSharp8);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Consumer", new[] { CSharpSyntaxTree.ParseText(source, options) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);

        Assert.Empty(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
    }
}
