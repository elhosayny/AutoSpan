using AutoSpan;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

public sealed class GeneratedDocumentationTests
{
    [Fact]
    public void GeneratedConsumerApiHasWellFormedDocumentationInCSharp8()
    {
        const string source = """
            using AutoSpan;
            [Traced] public interface IExample
            {
                /// <summary>Processes the supplied value.</summary>
                void Process([SpanTag] string value);
                void TracedExample();
            }
            """;
        var options = new CSharpParseOptions(LanguageVersion.CSharp8, DocumentationMode.Diagnose);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path))
            .Concat(new[] { MetadataReference.CreateFromFile(typeof(Microsoft.Extensions.DependencyInjection.IServiceCollection).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(Microsoft.Extensions.DependencyInjection.IKeyedServiceProvider).Assembly.Location) });
        var compilation = CSharpCompilation.Create("Consumer", new[] { CSharpSyntaxTree.ParseText(source, options) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);

        var generated = driver.GetRunResult().Results.Single().GeneratedSources;
        string attributes = string.Join("\n", generated.Where(item => item.HintName.Contains("Attribute")).Select(item => item.SourceText.ToString()));
        string decorator = generated.Single(item => item.HintName.StartsWith("AutoSpan.") && item.HintName.Length > 50).SourceText.ToString();
        string dependencyInjection = generated.Single(item => item.HintName == "AutoSpan.DependencyInjection.g.cs").SourceText.ToString();

        Assert.Contains("<summary>Generates a tracing decorator", attributes);
        Assert.Contains("<param name=\"name\">", attributes);
        Assert.Contains("<param name=\"inner\">", decorator);
        Assert.Equal(2, decorator.Split("/// <inheritdoc/>").Length - 1);
        Assert.Contains("<param name=\"services\">", dependencyInjection);
        Assert.Empty(output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error
            || diagnostic.Id is "CS1570" or "CS1572" or "CS1573" or "CS1587"));
    }
}
