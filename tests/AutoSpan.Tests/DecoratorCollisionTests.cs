using AutoSpan;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public sealed class DecoratorCollisionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CollisionReportsActionableErrorAndOmitsConflictingDecorators(bool includeDependencyInjection)
    {
        const string source = """
            using AutoSpan;
            namespace Orders
            {
                [Traced] public interface IOrder { void M(); }
                [Traced] public interface Order { void M(); }
                [Traced] public interface ICustomer { void M(); }
            }
            namespace Other { [Traced] public interface IOrder { void M(); } }
            """;
        var (driver, compilation) = Run(source, includeDependencyInjection);
        var diagnostic = Assert.Single(driver.GetRunResult().Diagnostics, d => d.Id == "AS0001");
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("global::Orders.IOrder", diagnostic.GetMessage());
        Assert.Contains("global::Orders.Order", diagnostic.GetMessage());
        Assert.Contains("TracedOrder", diagnostic.GetMessage());
        Assert.Contains("rename", diagnostic.GetMessage());
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        Assert.Null(compilation.GetTypeByMetadataName("Orders.TracedOrder"));
        Assert.NotNull(compilation.GetTypeByMetadataName("Orders.TracedCustomer"));
        Assert.NotNull(compilation.GetTypeByMetadataName("Other.TracedOrder"));
        if (includeDependencyInjection)
        {
            var di = Assert.Single(driver.GetRunResult().GeneratedTrees,
                tree => tree.FilePath.EndsWith("AutoSpan.DependencyInjection.g.cs"));
            Assert.DoesNotContain("global::Orders.@TracedOrder", di.ToString());
            Assert.Contains("global::Orders.@TracedCustomer", di.ToString());
        }
    }

    [Fact]
    public void SameDecoratorNameInDifferentNamespacesCompilesInCSharp8()
    {
        const string source = """
            using AutoSpan;
            namespace One { [Traced] public interface IOrder { void M(); } }
            namespace Two { [Traced] public interface Order { void M(); } }
            """;
        var (driver, compilation) = Run(source, false);
        Assert.DoesNotContain(driver.GetRunResult().Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        Assert.NotNull(compilation.GetTypeByMetadataName("One.TracedOrder"));
        Assert.NotNull(compilation.GetTypeByMetadataName("Two.TracedOrder"));
    }

    private static (GeneratorDriver Driver, Compilation Compilation) Run(string source, bool includeDependencyInjection)
    {
        var options = new CSharpParseOptions(LanguageVersion.CSharp8);
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).ToList();
        if (includeDependencyInjection)
        {
            paths.Add(typeof(IServiceCollection).Assembly.Location);
            paths.Add(typeof(ServiceCollection).Assembly.Location);
        }
        var references = paths.Distinct(StringComparer.OrdinalIgnoreCase).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Consumer", new[] { CSharpSyntaxTree.ParseText(source, options) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        return (driver, output);
    }
}
