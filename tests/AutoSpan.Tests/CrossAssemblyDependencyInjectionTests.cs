using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.Loader;
using AutoSpan;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

public sealed class CrossAssemblyDependencyInjectionTests
{
    private const string LibraryAssembly = "CrossAssemblyTracingLibrary";
    private const string HostAssembly = "CrossAssemblyTracingHost";
    private static readonly Lazy<Func<bool, bool, int>> RunHost = new(CompileHost);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void HostMustCallLibraryRegistrationToTraceReferencedService(bool useLibraryRegistration, bool fail)
    {
        var stopped = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == LibraryAssembly || source.Name == HostAssembly,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = stopped.Add
        };
        ActivitySource.AddActivityListener(listener);

        if (fail)
        {
            var error = Assert.Throws<InvalidOperationException>(() => RunHost.Value(useLibraryRegistration, true));
            Assert.Equal("private exception message", error.Message);
        }
        else
        {
            Assert.Equal(42, RunHost.Value(useLibraryRegistration, false));
        }

        Assert.Single(stopped, span => span.Source.Name == HostAssembly && span.OperationName == "ILocalService.Read");

        if (!useLibraryRegistration)
        {
            Assert.DoesNotContain(stopped, span => span.Source.Name == LibraryAssembly);
            return;
        }

        var librarySpan = Assert.Single(stopped, span => span.Source.Name == LibraryAssembly);
        Assert.Equal("ILibraryService.Read", librarySpan.OperationName);
        Assert.Null(librarySpan.StatusDescription);
        Assert.Empty(librarySpan.Events);
        if (fail)
        {
            Assert.Equal(ActivityStatusCode.Error, librarySpan.Status);
            Assert.Collection(librarySpan.TagObjects.OrderBy(tag => tag.Key, StringComparer.Ordinal),
                tag =>
                {
                    Assert.Equal("error.type", tag.Key);
                    Assert.Equal(typeof(InvalidOperationException).FullName, tag.Value);
                },
                AssertPublicTag);
        }
        else
        {
            Assert.Equal(ActivityStatusCode.Unset, librarySpan.Status);
            Assert.Collection(librarySpan.TagObjects, AssertPublicTag);
        }
    }

    private static void AssertPublicTag(KeyValuePair<string, object?> tag)
    {
        Assert.Equal("visible", tag.Key);
        Assert.Equal("public value", tag.Value);
    }

    private static Func<bool, bool, int> CompileHost()
    {
        const string librarySource = """
            using System;
            using AutoSpan;
            using Microsoft.Extensions.DependencyInjection;

            namespace LibraryServices
            {
                [Traced]
                public interface ILibraryService
                {
                    int Read([SpanTag("visible")] string visible, string privateArgument, bool fail);
                }

                public sealed class LibraryService : ILibraryService
                {
                    public int Read(string visible, string privateArgument, bool fail)
                    {
                        if (fail)
                        {
                            throw new InvalidOperationException("private exception message");
                        }

                        return 41;
                    }
                }

                public static class LibraryTracing
                {
                    public static IServiceCollection AddLibraryTracing(this IServiceCollection services)
                        => services.AddAutoSpan();
                }
            }
            """;

        const string hostSource = """
            using AutoSpan;
            using LibraryServices;
            using Microsoft.Extensions.DependencyInjection;

            [Traced]
            public interface ILocalService
            {
                int Read();
            }

            public sealed class LocalService : ILocalService
            {
                public int Read() => 1;
            }

            public static class Host
            {
                public static int Run(bool useLibraryRegistration, bool fail)
                {
                    var services = new ServiceCollection();
                    services.AddScoped<ILibraryService, LibraryService>();
                    services.AddScoped<ILocalService, LocalService>();
                    services.AddAutoSpan();
                    if (useLibraryRegistration)
                    {
                        services.AddLibraryTracing();
                    }

                    using var provider = services.BuildServiceProvider(validateScopes: true);
                    using var scope = provider.CreateScope();
                    return scope.ServiceProvider.GetRequiredService<ILocalService>().Read()
                        + scope.ServiceProvider.GetRequiredService<ILibraryService>().Read("public value", "private argument", fail);
                }
            }
            """;

        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)).ToArray();
        byte[] library = Compile(LibraryAssembly, librarySource, references);
        byte[] host = Compile(HostAssembly, hostSource,
            [.. references, MetadataReference.CreateFromImage(ImmutableArray.CreateRange(library))]);
        using var libraryStream = new MemoryStream(library);
        AssemblyLoadContext.Default.LoadFromStream(libraryStream);
        using var hostStream = new MemoryStream(host);
        var assembly = AssemblyLoadContext.Default.LoadFromStream(hostStream);
        return assembly.GetType("Host")!.GetMethod("Run")!.CreateDelegate<Func<bool, bool, int>>();
    }

    private static byte[] Compile(string assemblyName, string source, IEnumerable<MetadataReference> references)
    {
        var options = new CSharpParseOptions(LanguageVersion.CSharp8);
        var compilation = CSharpCompilation.Create(assemblyName,
            new[] { CSharpSyntaxTree.ParseText(source, options) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, generalDiagnosticOption: ReportDiagnostic.Error));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        using var stream = new MemoryStream();
        var result = output.Emit(stream);
        Assert.True(result.Success, assemblyName + Environment.NewLine + string.Join(Environment.NewLine, result.Diagnostics));
        return stream.ToArray();
    }
}
