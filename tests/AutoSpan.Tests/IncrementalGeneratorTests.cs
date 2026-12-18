using AutoSpan;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

public sealed class IncrementalGeneratorTests
{
    [Fact]
    public void ReusesUnchangedModelsAndInvalidatesChangedInterfaces()
    {
        const string source = """
            using AutoSpan;
            namespace Example
            {
                [Traced] public interface IOrder { void Place([SpanTag] string orderId, string secret); }
            }
            """;
        var options = new CSharpParseOptions(LanguageVersion.CSharp8);
        var tracedTree = CSharpSyntaxTree.ParseText(source, options, path: "Order.cs");
        var unrelatedTree = CSharpSyntaxTree.ParseText("class Other { }", options, path: "Other.cs");
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Consumer", new[] { tracedTree, unrelatedTree }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        driver = Run(driver, compilation);
        var original = Decorator(driver);
        Assert.Contains("SetTag(\"orderId\"", original);
        Assert.DoesNotContain("SetTag(\"secret\"", original);
        Assert.DoesNotContain(".Message", original);

        driver = Run(driver, compilation);
        AssertReasons(driver, "AutoSpan.Analysis", IncrementalStepRunReason.Unchanged);
        AssertReasons(driver, "AutoSpan.Interfaces", IncrementalStepRunReason.Cached);
        AssertReasons(driver, "AutoSpan.Output", IncrementalStepRunReason.Cached);
        Assert.Equal(original, Decorator(driver));

        var editedUnrelated = CSharpSyntaxTree.ParseText("class Other { int Value; }", options, path: "Other.cs");
        compilation = compilation.ReplaceSyntaxTree(unrelatedTree, editedUnrelated);
        driver = Run(driver, compilation);
        AssertReasons(driver, "AutoSpan.Analysis", IncrementalStepRunReason.Unchanged);
        AssertReasons(driver, "AutoSpan.Interfaces", IncrementalStepRunReason.Cached);
        AssertReasons(driver, "AutoSpan.AllInterfaces", IncrementalStepRunReason.Cached);
        AssertReasons(driver, "AutoSpan.Output", IncrementalStepRunReason.Cached);
        Assert.Equal(original, Decorator(driver));

        var editedTraced = CSharpSyntaxTree.ParseText(source.Replace("Place(", "Submit("), options, path: "Order.cs");
        compilation = compilation.ReplaceSyntaxTree(tracedTree, editedTraced);
        driver = Run(driver, compilation);
        AssertReasons(driver, "AutoSpan.Interfaces", IncrementalStepRunReason.Modified);
        AssertReasons(driver, "AutoSpan.AllInterfaces", IncrementalStepRunReason.Modified);
        AssertReasons(driver, "AutoSpan.Output", IncrementalStepRunReason.Modified);
        Assert.Contains("Submit", Decorator(driver));
        Assert.DoesNotContain("Place", Decorator(driver));

        var customName = CSharpSyntaxTree.ParseText(source.Replace("void Place(", "[SpanName(\"order.submit\")] void Submit("),
            options, path: "Order.cs");
        driver = Run(driver, compilation.ReplaceSyntaxTree(editedTraced, customName));
        AssertReasons(driver, "AutoSpan.Interfaces", IncrementalStepRunReason.Modified);
        AssertReasons(driver, "AutoSpan.Output", IncrementalStepRunReason.Modified);
        Assert.Contains("StartActivity(\"order.submit\")", Decorator(driver));
        Assert.DoesNotContain("IOrder.Submit", Decorator(driver));

        var skipped = CSharpSyntaxTree.ParseText(source.Replace("void Place(", "[SkipTracing, SpanName(\"order.submit\")] void Submit("),
            options, path: "Order.cs");
        driver = Run(driver, compilation.ReplaceSyntaxTree(editedTraced, skipped));
        AssertReasons(driver, "AutoSpan.Interfaces", IncrementalStepRunReason.Modified);
        AssertReasons(driver, "AutoSpan.Output", IncrementalStepRunReason.Modified);
        Assert.Contains("this._inner.@Submit(@orderId, @secret);", Decorator(driver));
        Assert.DoesNotContain("ActivitySource", Decorator(driver));
        Assert.DoesNotContain("SetTag", Decorator(driver));

        const string kindAnnotation = "[SpanKind(System.Diagnostics.ActivityKind.Client)] ";
        var withKind = CSharpSyntaxTree.ParseText(customName.ToString().Replace("void Submit(", kindAnnotation + "void Submit("),
            options, path: "Order.cs");
        driver = Run(driver, compilation.ReplaceSyntaxTree(editedTraced, customName));
        driver = Run(driver, compilation.ReplaceSyntaxTree(editedTraced, withKind));
        AssertReasons(driver, "AutoSpan.Interfaces", IncrementalStepRunReason.Modified);
        AssertReasons(driver, "AutoSpan.Output", IncrementalStepRunReason.Modified);
        Assert.Contains("StartActivity(\"order.submit\", global::System.Diagnostics.ActivityKind.Client)", Decorator(driver));
    }

    [Fact]
    public void GetterTypeEditInvalidatesCachedOutput()
    {
        // Arrange
        const string source = "#nullable enable\n[AutoSpan.Traced] public interface IQueue { string Label { get; } }";
        var options = new CSharpParseOptions(LanguageVersion.CSharp8);
        var tree = CSharpSyntaxTree.ParseText(source, options);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Consumer", new[] { tree }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        driver = Run(driver, compilation);

        // Act
        var unchanged = Run(driver, compilation.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(source + " ", options)));
        var edited = CSharpSyntaxTree.ParseText(source.Replace("string Label", "string? Label"), options);
        var changed = Run(unchanged, compilation.ReplaceSyntaxTree(tree, edited));

        // Assert
        AssertReasons(unchanged, "AutoSpan.Output", IncrementalStepRunReason.Cached);
        Assert.Contains("string @Label", Decorator(unchanged));
        AssertReasons(changed, "AutoSpan.Output", IncrementalStepRunReason.Modified);
        Assert.Contains("string? @Label", Decorator(changed));
        Assert.DoesNotContain("ActivitySource", Decorator(changed));
    }

    [Fact]
    public void UpdatesValidationLocationAfterAnEditAndRemovesItAfterCorrection()
    {
        const string source = "using AutoSpan; [Traced] public interface IExample { void M([SpanTag] object value); }";
        var options = new CSharpParseOptions(LanguageVersion.CSharp8);
        var originalTree = CSharpSyntaxTree.ParseText(source, options, path: "Example.cs");
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("ValidationConsumer", new[] { originalTree }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics);
        var original = Assert.Single(diagnostics);
        Assert.Equal("AS0004", original.Id);
        Assert.Equal(0, original.Location.GetLineSpan().StartLinePosition.Line);

        var movedTree = CSharpSyntaxTree.ParseText("\n\n" + source, options, path: "Example.cs");
        var moved = compilation.ReplaceSyntaxTree(originalTree, movedTree);
        driver = driver.RunGeneratorsAndUpdateCompilation(moved, out _, out diagnostics);
        var movedError = Assert.Single(diagnostics);
        Assert.Equal("AS0004", movedError.Id);
        Assert.Same(movedTree, movedError.Location.SourceTree);
        Assert.Equal(2, movedError.Location.GetLineSpan().StartLinePosition.Line);

        var fixedTree = CSharpSyntaxTree.ParseText(source.Replace("object value", "string value"), options, path: "Example.cs");
        driver.RunGeneratorsAndUpdateCompilation(moved.ReplaceSyntaxTree(movedTree, fixedTree), out var output, out diagnostics);
        Assert.Empty(diagnostics);
        Assert.NotNull(output.GetTypeByMetadataName("TracedExample"));
    }

    private static GeneratorDriver Run(GeneratorDriver driver, Compilation compilation)
    {
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(output.GetDiagnostics(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        return driver;
    }

    private static string Decorator(GeneratorDriver driver) => driver.GetRunResult().Results.Single().GeneratedSources
        .Single(source => source.HintName.StartsWith("AutoSpan.") && source.HintName.Length > 50).SourceText.ToString();

    private static void AssertReasons(GeneratorDriver driver, string stage, IncrementalStepRunReason expected)
    {
        var steps = driver.GetRunResult().Results.Single().TrackedSteps[stage];
        Assert.NotEmpty(steps);
        Assert.All(steps.SelectMany(step => step.Outputs), output => Assert.Equal(expected, output.Reason));
    }
}
