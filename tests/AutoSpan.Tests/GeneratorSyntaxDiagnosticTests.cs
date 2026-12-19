using AutoSpan;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

public sealed class GeneratorSyntaxDiagnosticTests
{
    [Fact]
    public void GettersHidingObjectMembersCompileWithWarningsAsErrorsInCSharp8()
    {
        // Arrange
        const string source = """
            [AutoSpan.Traced] public interface IQueue
            {
                int Count { get; }
                int GetType { get; }
                int ToString { get; }
                int Equals { get; }
                int GetHashCode { get; }
                int ReferenceEquals { get; }
                int MemberwiseClone { get; }
                int Finalize { get; }
                int TracedQueue { get; }
                System.Threading.Tasks.Task DrainAsync();
            }
            public class Consumer
            {
                public int Read(TracedQueue queue) => queue.Count + queue.GetType + queue.ToString
                    + queue.Equals + queue.GetHashCode + queue.ReferenceEquals + queue.MemberwiseClone
                    + queue.Finalize + ((IQueue)queue).TracedQueue;
            }
            """;

        // Act
        var (driver, compilation) = Run(source, warningsAsErrors: true);

        // Assert
        Assert.Empty(driver.GetRunResult().Diagnostics);
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning));
    }

    [Fact]
    public void QueueGettersCompileAlongsideAsyncMethodsInCSharp8()
    {
        // Arrange
        const string source = """
            #nullable enable
            using AutoSpan;
            [Traced] public interface IQueue
            {
                int Count { get; }
                System.Threading.Tasks.Task DrainAsync();
                string? @class { get; }
                int Source { get; }
                int _inner { get; }
                int TracedQueue { get; }
            }
            """;

        // Act
        var (driver, compilation) = Run(source);

        // Assert
        Assert.Empty(driver.GetRunResult().Diagnostics);
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning));
        var queue = compilation.GetTypeByMetadataName("TracedQueue")!;
        var property = Assert.IsAssignableFrom<IPropertySymbol>(Assert.Single(queue.GetMembers("class")));
        Assert.Equal(NullableAnnotation.Annotated, property.NullableAnnotation);
    }

    [Theory]
    [InlineData("[MaybeNull] string Optional { get; }", "[NotNull] string? Required { get; }")]
    [InlineData("string Optional { [return: MaybeNull] get; }", "string? Required { [return: NotNull] get; }")]
    public void GetterFlowContractsApplyToDirectCallsInCSharp8(string optional, string required)
    {
        // Arrange
        string source = $$"""
            #nullable enable
            using System.Diagnostics.CodeAnalysis;
            [AutoSpan.Traced] public interface IQueue
            {
                {{optional}}
                {{required}}
                {{optional.Replace("Optional", "TracedQueue")}}
            }
            public class Consumer
            {
                public int Read(TracedQueue queue) => queue.Required.Length + (queue.Optional?.Length ?? 0);
            }
            """;

        // Act
        var (driver, compilation) = Run(source, warningsAsErrors: true);
        var (_, uncheckedRead) = Run(source.Replace("(queue.Optional?.Length ?? 0)", "queue.Optional.Length"), warningsAsErrors: true);

        // Assert
        Assert.Empty(driver.GetRunResult().Diagnostics);
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning));
        var error = Assert.Single(uncheckedRead.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal("CS8602", error.Id);
        Assert.True(error.IsWarningAsError);
        AssertSourceLocation(error, "queue.Optional");
        var contract = compilation.GetTypeByMetadataName("IQueue")!;
        var decorator = compilation.GetTypeByMetadataName("TracedQueue")!;
        foreach (var property in contract.GetMembers().OfType<IPropertySymbol>())
        {
            var implementation = Assert.IsAssignableFrom<IPropertySymbol>(decorator.FindImplementationForInterfaceMember(property));
            Assert.Equal(property.GetMethod!.GetReturnTypeAttributes().Select(a => a.AttributeClass?.Name),
                implementation.GetMethod!.GetReturnTypeAttributes().Select(a => a.AttributeClass?.Name));
        }
    }

    [Theory]
    [InlineData("System.Collections.Generic.List<int*[]>")]
    [InlineData("Outer<int*[]>.Nested")]
    public void NestedUnsafeGetterOnlyBlocksItsOwnInterfaceInCSharp8(string type)
    {
        // Arrange
        string source = $$"""
            public class Outer<T> { public class Nested { } }
            [AutoSpan.Traced] public unsafe interface IInvalid { {{type}} Values { get; } }
            [AutoSpan.Traced] public interface IValid { Outer<int[]>.Nested Values { get; } }
            """;

        // Act
        var (driver, compilation) = Run(source, allowUnsafe: true);

        // Assert
        var error = Assert.Single(driver.GetRunResult().Diagnostics);
        Assert.Equal("AS0003", error.Id);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains("unsafe", error.GetMessage());
        AssertSourceLocation(error, "Values");
        Assert.Null(compilation.GetTypeByMetadataName("TracedInvalid"));
        Assert.NotNull(compilation.GetTypeByMetadataName("TracedValid"));
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Fact]
    public void ValidSyntaxCompilesAsCSharp8()
    {
        const string source = """
            #nullable enable
            using AutoSpan;
            namespace @class.@namespace
            {
                [Traced] public interface @interface
                {
                    string @return([SpanTag("quoted\"name")] string @string, string secret);
                    int @return(int @event);
                    T @new<T, U>(T value) where T : class, System.Collections.Generic.IEnumerable<U>, new() where U : struct;
                }
            }
            [Traced] internal interface IGlobal { void M([SpanTag] int? value); }
            namespace Outer.Inner { [Traced] public interface IPlain { void M(); } }
            """;
        var (driver, compilation) = Run(source);
        Assert.Empty(driver.GetRunResult().Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.NotNull(compilation.GetTypeByMetadataName("class.namespace.Tracedinterface"));
        Assert.NotNull(compilation.GetTypeByMetadataName("TracedGlobal"));
        Assert.NotNull(compilation.GetTypeByMetadataName("Outer.Inner.TracedPlain"));
        var decorators = driver.GetRunResult().GeneratedTrees.Where(t => t.ToString().Contains("sealed class @Traced")).ToArray();
        Assert.Equal(3, decorators.Length);
        Assert.Equal(3, decorators.Select(t => t.FilePath).Distinct().Count());
        Assert.All(decorators, tree => Assert.StartsWith("// <auto-generated/>\n#nullable enable", tree.ToString()));
        var escaped = Assert.Single(decorators, t => t.ToString().Contains("Tracedinterface")).ToString();
        Assert.Contains("quoted\\\"name", escaped);
        Assert.DoesNotContain("SetTag(\"secret\"", escaped);
        Assert.Contains("= @string;", escaped);
        Assert.DoesNotContain("= @secret;", escaped);
        Assert.DoesNotContain(".Message", escaped);
    }

    [Theory]
    [InlineData("[Traced] public interface IExample<T> { void M(); }", "AS0002", "IExample", "non-generic")]
    [InlineData("public interface IBase { void M(); } [Traced] public interface IExample : IBase { }", "AS0002", "IExample", "without base interfaces")]
    [InlineData("public class Container { [Traced] public interface IExample { void M(); } }", "AS0002", "IExample", "namespace scope")]
    [InlineData("[Traced] public interface IExample { event System.Action Changed; }", "AS0003", "Changed", "ordinary instance method")]
    [InlineData("[Traced] public interface IExample { static void M() { } }", "AS0003", "M", "use an instance method")]
    [InlineData("[Traced] public interface IExample { void M(out int value); }", "AS0003", "value", "pass this parameter by value")]
    [InlineData("[Traced] public interface IExample { ref readonly int M(); }", "AS0003", "M", "return by value")]
    public void UnsupportedInterfacesReportSourceDiagnostics(string declaration, string id, string identifier, string remedy)
    {
        var (driver, compilation) = Run("using AutoSpan; " + declaration);
        var error = Assert.Single(driver.GetRunResult().Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal(id, error.Id);
        Assert.Contains(remedy, error.GetMessage());
        AssertSourceLocation(error, identifier);
        Assert.Null(compilation.GetTypeByMetadataName("TracedExample"));
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Theory]
    [InlineData("int Value { get; set; }", "Value", "get-only")]
    [InlineData("int Value { set; }", "Value", "get-only")]
    [InlineData("int Value { get; init; }", "Value", "get-only")]
    [InlineData("int this[int i] { get; }", "this", "indexer")]
    [InlineData("ref int Value { get; }", "Value", "return by value")]
    [InlineData("ref readonly int Value { get; }", "Value", "return by value")]
    [InlineData("static abstract int Value { get; }", "Value", "instance property")]
    [InlineData("static int Value => 1;", "Value", "instance property")]
    [InlineData("int Value => 1;", "Value", "abstract getter")]
    [InlineData("protected int Value { get; }", "Value", "public property")]
    public void UnsupportedPropertiesOnlyBlockTheirOwnInterface(string member, string identifier, string remedy)
    {
        // Arrange
        string source = $$"""
            using AutoSpan;
            [Traced] public interface IInvalid { {{member}} void Run(); }
            [Traced] public interface IValid { int Count { get; } }
            """;

        // Act
        var (driver, compilation) = Run(source, LanguageVersion.CSharp11);

        // Assert
        var result = driver.GetRunResult();
        var error = Assert.Single(result.Diagnostics);
        Assert.Equal("AS0003", error.Id);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains(remedy, error.GetMessage());
        AssertSourceLocation(error, identifier);
        Assert.Null(compilation.GetTypeByMetadataName("TracedInvalid"));
        Assert.NotNull(compilation.GetTypeByMetadataName("TracedValid"));
        var di = Assert.Single(result.GeneratedTrees, tree => tree.FilePath.EndsWith("AutoSpan.DependencyInjection.g.cs"));
        Assert.DoesNotContain("IInvalid", di.ToString());
        Assert.Contains("IValid", di.ToString());
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Theory]
    [InlineData("[SpanTag] decimal value", "nullable supported type")]
    [InlineData("[SpanTag] object value", "nullable supported type")]
    [InlineData("[SpanTag] int[] value", "nullable supported type")]
    [InlineData("[SpanTag(\"\")] string value", "non-empty tag name")]
    [InlineData("[SpanTag(null)] string value", "non-empty tag name")]
    public void InvalidTagsReportSourceDiagnostics(string parameter, string remedy)
    {
        var (driver, compilation) = Run("using AutoSpan; [Traced] public interface IExample { void M(" + parameter + "); }");
        var error = Assert.Single(driver.GetRunResult().Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal("AS0004", error.Id);
        Assert.Contains(remedy, error.GetMessage());
        AssertSourceLocation(error, parameter.Substring(1, parameter.IndexOf(']') - 1));
        Assert.Null(compilation.GetTypeByMetadataName("TracedExample"));
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Fact]
    public void InvalidInterfaceDoesNotBlockValidDecoratorOrGenerateInvalidDiRegistration()
    {
        const string source = """
            using AutoSpan;
            [Traced] public interface IInvalid { void M([SpanTag] object value); }
            [Traced] public interface IValid { void M(); }
            """;
        var (driver, compilation) = Run(source);
        Assert.Equal("AS0004", Assert.Single(driver.GetRunResult().Diagnostics).Id);
        Assert.Null(compilation.GetTypeByMetadataName("TracedInvalid"));
        Assert.NotNull(compilation.GetTypeByMetadataName("TracedValid"));
        var registrations = Assert.Single(driver.GetRunResult().GeneratedTrees, tree => tree.FilePath.EndsWith("AutoSpan.DependencyInjection.g.cs"));
        Assert.DoesNotContain("IInvalid", registrations.ToString());
        Assert.Contains("IValid", registrations.ToString());
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"\"")]
    [InlineData("\" \t \"")]
    public void InvalidActivityNamesReportSourceDiagnostics(string literal)
    {
        string attribute = "[SpanName(" + literal + ")]";
        var (driver, compilation) = Run("using AutoSpan; [Traced] public interface IExample { " + attribute + " void M(); }");
        var error = Assert.Single(driver.GetRunResult().Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal("AS0005", error.Id);
        Assert.Contains("non-empty, non-whitespace activity name", error.GetMessage());
        AssertSourceLocation(error, attribute.Substring(1, attribute.Length - 2));
        Assert.Null(compilation.GetTypeByMetadataName("TracedExample"));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("5")]
    public void InvalidActivityKindsReportSourceDiagnostics(string value)
    {
        string attribute = "SpanKind((System.Diagnostics.ActivityKind)" + value + ")";
        var (driver, compilation) = Run("using AutoSpan; [Traced] public interface IExample { [" + attribute + "] void M(); }");
        var error = Assert.Single(driver.GetRunResult().Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal("AS0006", error.Id);
        AssertSourceLocation(error, attribute);
        Assert.Null(compilation.GetTypeByMetadataName("TracedExample"));
    }

    [Fact]
    public void DuplicateTagKeysWarnAtEachLaterAttributeWithoutChangingGeneration()
    {
        // Arrange
        const string source = """
            using AutoSpan;
            [Traced] public interface IExample
            {
                void M([SpanTag] int id, [SpanTag("id")] long? second, [SpanTag("id")] string third, string secret);
                void M([SpanTag("id")] int first, [SpanTag] int id);
                void Other([SpanTag("x")] int a, [SpanTag("x")] int b);
            }
            """;

        // Act
        var (driver, compilation) = Run(source);
        var result = driver.GetRunResult();

        // Assert
        Assert.Collection(result.Diagnostics,
            d => AssertDuplicate(d, "id", "SpanTag(\"id\")", "long? second"),
            d => AssertDuplicate(d, "id", "SpanTag(\"id\")", "string third"),
            d => AssertDuplicate(d, "id", "SpanTag", "int id);"),
            d => AssertDuplicate(d, "x", "SpanTag(\"x\")", "int b"));
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        var decorator = compilation.GetTypeByMetadataName("TracedExample");
        Assert.NotNull(decorator);
        string generated = decorator.DeclaringSyntaxReferences.Single().SyntaxTree.ToString();
        Assert.Equal(5, generated.Split("SetTag(\"id\"").Length - 1);
        Assert.DoesNotContain("SetTag(\"secret\"", generated);
        var registrations = Assert.Single(result.GeneratedTrees, tree => tree.FilePath.EndsWith("AutoSpan.DependencyInjection.g.cs"));
        Assert.Contains("IExample", registrations.ToString());

        void AssertDuplicate(Diagnostic diagnostic, string key, string attribute, string parameter)
        {
            Assert.Equal("AS0007", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.Contains($"'{key}'", diagnostic.GetMessage());
            Assert.Contains("distinct", diagnostic.GetMessage());
            AssertSourceLocation(diagnostic, attribute);
            Assert.Equal(source.IndexOf(attribute + "] " + parameter, StringComparison.Ordinal), diagnostic.Location.SourceSpan.Start);
        }
    }

    [Fact]
    public void DuplicateTagChecksIgnoreCaseDifferencesSeparateMethodsAndSkippedMethods()
    {
        // Arrange
        const string source = """
            using AutoSpan;
            [Traced] public interface IExample
            {
                void M([SpanTag] int id, [SpanTag("ID")] int other);
                void M([SpanTag] string id);
                void Other([SpanTag] int id);
                [SkipTracing] void Skip([SpanTag] int id, [SpanTag("id")] int next);
            }
            """;

        // Act
        var (driver, compilation) = Run(source);

        // Assert
        Assert.Empty(driver.GetRunResult().Diagnostics);
        Assert.NotNull(compilation.GetTypeByMetadataName("TracedExample"));
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void InvalidTagsNeitherReserveNorConflictWithValidKeys()
    {
        // Arrange
        const string source = """
            using AutoSpan;
            [Traced] public interface IExample
            {
                void M([SpanTag("id")] object bad, [SpanTag] int id, [SpanTag("id")] object alsoBad);
                void Empty([SpanTag("")] int a, [SpanTag("")] int b);
                [SkipTracing] void Skip([SpanTag] object invalid);
            }
            """;

        // Act
        var (driver, compilation) = Run(source);

        // Assert
        var diagnostics = driver.GetRunResult().Diagnostics;
        Assert.Equal(5, diagnostics.Length);
        Assert.All(diagnostics, d => Assert.Equal("AS0004", d.Id));
        Assert.Null(compilation.GetTypeByMetadataName("TracedExample"));
    }

    private static void AssertSourceLocation(Diagnostic diagnostic, string text)
    {
        Assert.True(diagnostic.Location.IsInSource);
        Assert.Equal("Consumer.cs", diagnostic.Location.GetLineSpan().Path);
        Assert.Equal(text, diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
    }

    [Fact]
    public void SupportedTagsAndConstraintsCompileAsCSharp8()
    {
        const string source = """
            #nullable enable
            using AutoSpan;
            [Traced] public interface IExample
            {
                void M([SpanTag] string? a, [SpanTag] bool? b, [SpanTag] int? c,
                    [SpanTag] long? d, [SpanTag] double? e);
                T Value<T>(T value) where T : unmanaged;
                T Reference<T>(T value) where T : class?;
                T NonNull<T>(T value) where T : notnull;
            }
            """;
        var (driver, compilation) = Run(source);
        Assert.Empty(driver.GetRunResult().Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    private static (GeneratorDriver Driver, Compilation Compilation) Run(string source, LanguageVersion version = LanguageVersion.CSharp8,
        bool allowUnsafe = false, bool warningsAsErrors = false)
    {
        var options = new CSharpParseOptions(version);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("SyntaxConsumer", new[] { CSharpSyntaxTree.ParseText(source, options, path: "Consumer.cs") }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: allowUnsafe,
                generalDiagnosticOption: warningsAsErrors ? ReportDiagnostic.Error : ReportDiagnostic.Default));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        return (driver, output);
    }
}
