using System.Collections.Concurrent;
using System.Diagnostics;
using AutoSpan;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

public sealed class GenericMethodTests
{
    [Fact]
    public async Task GenericCallsDelegateAndTrace()
    {
        var stopped = new ConcurrentBag<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == typeof(IGenericService).Assembly.GetName().Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Add
        };
        ActivitySource.AddActivityListener(listener);
        var service = new TracedGenericService(new GenericService());
        Assert.Equal(42, service.Echo(42));
        Assert.Equal("value", await service.EchoAsync("value"));
        Assert.NotNull(service.Create<List<int>>());
        Assert.Throws<InvalidOperationException>(() => service.Fail("secret"));
        Assert.Single(stopped, activity => activity.OperationName == "IGenericService.Echo");
        Assert.Single(stopped, activity => activity.OperationName == "IGenericService.EchoAsync");
        var error = Assert.Single(stopped, activity => activity.OperationName == "IGenericService.Fail");
        Assert.Equal(ActivityStatusCode.Error, error.Status);
        Assert.Equal(typeof(InvalidOperationException).FullName, error.GetTagItem("error.type"));
        Assert.DoesNotContain(error.TagObjects, tag => Equals(tag.Value, "secret"));
    }

    [Fact]
    public void GenericMethodsCompileInCSharp8()
    {
        const string source = """
            using AutoSpan;
            using System.Threading.Tasks;
            [Traced] public interface IExample
            {
                T Echo<T>(T value);
                Task<T> Get<T>() where T : class, new();
                T Number<T>(T value) where T : unmanaged;
                T NonNull<T>(T value) where T : notnull;
                T Nullable<T>(T value) where T : class?;
                void Keyword<@class>(@class __autoSpanActivity);
                void Combined<T, U>(T value) where T : System.Collections.Generic.IEnumerable<U> where U : struct;
                void Tagged<T>([SpanTag] int count, T untagged);
            }
            """;
        var (compilation, diagnostics) = Compile(source, LanguageVersion.CSharp8);
        Assert.Empty(diagnostics);
        Assert.Empty(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
    }

    [Theory]
    [InlineData("void M(ref int value);")]
    [InlineData("ref int M();")]
    [InlineData("void M<TracedExample>();")]
    public void OtherUnsupportedSignaturesStillFail(string member)
    {
        var (_, diagnostics) = Compile("using AutoSpan; [Traced] public interface IExample { " + member + " }", LanguageVersion.CSharp8);
        Assert.Equal("AS0003", Assert.Single(diagnostics).Id);
    }

    [Fact]
    public void GenericTypeParameterCannotBeTagged()
    {
        var (_, diagnostics) = Compile("using AutoSpan; [Traced] public interface IExample { void M<T>([SpanTag] T value); }", LanguageVersion.CSharp8);
        Assert.Equal("AS0004", Assert.Single(diagnostics).Id);
    }

    private static (Compilation Compilation, System.Collections.Immutable.ImmutableArray<Diagnostic> Diagnostics) Compile(string source, LanguageVersion version)
    {
        var options = new CSharpParseOptions(version);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("Consumer", new[] { CSharpSyntaxTree.ParseText(source, options) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        return (output, diagnostics);
    }
}
