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

    [Theory]
    [InlineData("[SpanTag] object value", "[SpanTag] string value", "AS0004")]
    [InlineData("[SpanTag] int id, [SpanTag(\"id\")] int next", "[SpanTag] int id, [SpanTag] int next", "AS0007")]
    public void UpdatesValidationLocationAfterAnEditAndRemovesItAfterCorrection(string parameters, string corrected, string id)
    {
        // Arrange
        string source = "using AutoSpan; [Traced] public interface IExample { void M(" + parameters + "); }";
        var options = new CSharpParseOptions(LanguageVersion.CSharp8);
        var originalTree = CSharpSyntaxTree.ParseText(source, options, path: "Example.cs");
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("ValidationConsumer", new[] { originalTree }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);

        var movedTree = CSharpSyntaxTree.ParseText("\n\n" + source, options, path: "Example.cs");
        var moved = compilation.ReplaceSyntaxTree(originalTree, movedTree);
        var fixedTree = CSharpSyntaxTree.ParseText(source.Replace(parameters, corrected), options, path: "Example.cs");

        // Act
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out var initial);
        driver = driver.RunGeneratorsAndUpdateCompilation(moved, out _, out var relocated);
        driver.RunGeneratorsAndUpdateCompilation(moved.ReplaceSyntaxTree(movedTree, fixedTree), out var output, out var diagnostics);

        // Assert
        var original = Assert.Single(initial);
        Assert.Equal(id, original.Id);
        Assert.Equal(0, original.Location.GetLineSpan().StartLinePosition.Line);
        var movedDiagnostic = Assert.Single(relocated);
        Assert.Equal(id, movedDiagnostic.Id);
        Assert.Same(movedTree, movedDiagnostic.Location.SourceTree);
        Assert.Equal(2, movedDiagnostic.Location.GetLineSpan().StartLinePosition.Line);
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
