using System.Collections.Concurrent;
using System.Diagnostics;
using AutoSpan;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

public sealed class SourceCollisionTests
{
    [Fact]
    public void CollidingMethodsForwardAndTrace()
    {
        var stopped = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == typeof(ISourceCollisionService).Assembly.GetName().Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Add
        };
        ActivitySource.AddActivityListener(listener);
        var service = new TracedSourceCollisionService(new SourceCollisionService());

        Assert.Equal(42, service.Source(42, "private value"));
        Assert.Equal(2, service.Source_());
        Assert.Equal(3, service._inner());
        Assert.Equal(4, service._inner_());
        var activity = Assert.Single(stopped, item => item.OperationName == "ISourceCollisionService.Source");
        Assert.Equal(42, activity.GetTagItem("value"));
        Assert.DoesNotContain(activity.TagObjects, tag => Equals(tag.Value, "private value"));
    }

    [Fact]
    public void CollidingMethodsCompileInCSharp8()
    {
        const string source = """
            using AutoSpan;
            [Traced] public interface IExample
            {
                void Source();
                void Source_();
                void _inner();
                void _inner_();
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
