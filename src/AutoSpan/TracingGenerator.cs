using System.Text;
using System.Linq;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace AutoSpan;

/// <summary>Discovers traced interfaces and generates tracing decorators and dependency injection support.</summary>
/// <remarks>The incremental pipeline converts symbols to value models before emitting source.</remarks>
[Generator(LanguageNames.CSharp)]
public sealed class TracingGenerator : IIncrementalGenerator
{
    private static readonly DiagnosticDescriptor DecoratorNameCollision = new DiagnosticDescriptor(
        "AS0001", "Decorator name collision",
        "Interfaces {0} generate the same decorator '{1}'; rename an interface or move it to a different namespace",
        "AutoSpan", DiagnosticSeverity.Error, isEnabledByDefault: true);

    /// <summary>Registers attribute generation, interface analysis, diagnostics, and source output.</summary>
    /// <param name="context">The Roslyn context used to configure the incremental pipeline.</param>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static output =>
        {
            output.AddSource("AutoSpan.TracedAttribute.g.cs", SourceText.From(AttributeSources.Traced, Encoding.UTF8));
            output.AddSource("AutoSpan.SpanTagAttribute.g.cs", SourceText.From(AttributeSources.SpanTag, Encoding.UTF8));
        });

        var interfaces = context.SyntaxProvider.ForAttributeWithMetadataName(
                "AutoSpan.TracedAttribute",
                static (node, _) => node is InterfaceDeclarationSyntax,
                static (context, _) => InterfaceAnalyzer.Analyze((INamedTypeSymbol)context.TargetSymbol))
            .WithTrackingName("AutoSpan.Interfaces");

        var dependencyInjectionAvailable = context.CompilationProvider
            .Select(static (compilation, _) =>
                compilation.GetTypeByMetadataName("Microsoft.Extensions.DependencyInjection.IServiceCollection") != null
                && compilation.GetTypeByMetadataName("Microsoft.Extensions.DependencyInjection.IKeyedServiceProvider") != null)
            .WithTrackingName("AutoSpan.DependencyInjectionAvailable");

        var allInterfaces = interfaces.Collect()
            .WithComparer(ModelCollectionComparer.Instance)
            .WithTrackingName("AutoSpan.AllInterfaces");

        context.RegisterSourceOutput(allInterfaces.WithTrackingName("AutoSpan.Collisions"), static (output, models) =>
        {
            foreach (var group in models.GroupBy(model => model.DecoratorType).Where(group => group.Count() > 1))
            {
                output.ReportDiagnostic(Diagnostic.Create(DecoratorNameCollision, Location.None,
                    string.Join(", ", group.Select(model => "'" + model.FullName + "'").OrderBy(name => name, System.StringComparer.Ordinal)),
                    group.Key));
            }
        });

        var registrations = allInterfaces
            .Combine(dependencyInjectionAvailable)
            .WithTrackingName("AutoSpan.DependencyInjection");

        context.RegisterSourceOutput(registrations, static (output, input) =>
        {
            if (input.Right && input.Left.Length > 0)
            {
                output.AddSource("AutoSpan.DependencyInjection.g.cs", SourceText.From(
                    DependencyInjectionEmitter.Emit(input.Left.Where(model => !HasCollision(model, input.Left)).ToImmutableArray()), Encoding.UTF8));
            }
        });

        context.RegisterSourceOutput(
            interfaces.Combine(allInterfaces).WithTrackingName("AutoSpan.Output"),
            static (output, input) =>
            {
                if (!HasCollision(input.Left, input.Right))
                {
                    output.AddSource(input.Left.Hint, SourceText.From(DecoratorEmitter.Emit(input.Left), Encoding.UTF8));
                }
            });
    }

    /// <summary>Determines whether another interface produces the same decorator type.</summary>
    /// <param name="model">The interface model to process.</param>
    /// <param name="models">The collected interface models.</param>
    /// <returns>True when the decorator type collides with another model.</returns>
    private static bool HasCollision(InterfaceModel model, System.Collections.Immutable.ImmutableArray<InterfaceModel> models) =>
        models.Count(other => other.DecoratorType == model.DecoratorType) > 1;
}
