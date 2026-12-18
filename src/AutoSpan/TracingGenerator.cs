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

    private static readonly DiagnosticDescriptor UnsupportedInterface = new DiagnosticDescriptor(
        "AS0002", "Unsupported traced interface", "Cannot trace interface '{0}': {1}",
        "AutoSpan", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor UnsupportedMember = new DiagnosticDescriptor(
        "AS0003", "Unsupported traced member", "Cannot generate a tracing decorator for '{0}': {1}",
        "AutoSpan", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidSpanTag = new DiagnosticDescriptor(
        "AS0004", "Invalid span tag", "Invalid [SpanTag] on parameter '{0}': {1}",
        "AutoSpan", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidSpanName = new DiagnosticDescriptor(
        "AS0005", "Invalid span name", "Invalid [SpanName] on method '{0}': {1}",
        "AutoSpan", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor InvalidSpanKind = new DiagnosticDescriptor(
        "AS0006", "Invalid span kind", "Invalid [SpanKind] on method '{0}': {1}",
        "AutoSpan", DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor DuplicateSpanTag = new DiagnosticDescriptor(
        GeneratorDiagnostic.DuplicateSpanTagId, "Duplicate span tag key", "Duplicate span tag key '{0}': {1}",
        "AutoSpan", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    /// <summary>Registers attribute generation, interface analysis, diagnostics, and source output.</summary>
    /// <param name="context">The Roslyn context used to configure the incremental pipeline.</param>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        context.RegisterPostInitializationOutput(static output =>
        {
            output.AddSource("AutoSpan.TracedAttribute.g.cs", SourceText.From(AttributeSources.Traced, Encoding.UTF8));
            output.AddSource("AutoSpan.SpanTagAttribute.g.cs", SourceText.From(AttributeSources.SpanTag, Encoding.UTF8));
            output.AddSource("AutoSpan.SpanKindAttribute.g.cs", SourceText.From(AttributeSources.SpanKind, Encoding.UTF8));
            output.AddSource("AutoSpan.SpanNameAttribute.g.cs", SourceText.From(AttributeSources.SpanName, Encoding.UTF8));
            output.AddSource("AutoSpan.SkipTracingAttribute.g.cs", SourceText.From(AttributeSources.SkipTracing, Encoding.UTF8));
        });

        var analyses = context.SyntaxProvider.ForAttributeWithMetadataName(
                "AutoSpan.TracedAttribute",
                static (node, _) => node is InterfaceDeclarationSyntax,
                static (context, _) => InterfaceAnalyzer.Analyze((INamedTypeSymbol)context.TargetSymbol))
            .WithTrackingName("AutoSpan.Analysis");

        var interfaces = analyses.Select(static (analysis, _) => analysis.Model)
            .WithTrackingName("AutoSpan.Interfaces");

        var validation = analyses.Where(static analysis => !analysis.Diagnostics.IsEmpty)
            .Select(static (analysis, _) => analysis.Diagnostics)
            .Combine(context.CompilationProvider)
            .WithTrackingName("AutoSpan.Validation");

        context.RegisterSourceOutput(validation, static (output, input) =>
        {
            foreach (var diagnostic in input.Left)
            {
                output.ReportDiagnostic(Diagnostic.Create(diagnostic.Id switch
                {
                    "AS0002" => UnsupportedInterface,
                    "AS0003" => UnsupportedMember,
                    "AS0004" => InvalidSpanTag,
                    "AS0005" => InvalidSpanName,
                    "AS0006" => InvalidSpanKind,
                    GeneratorDiagnostic.DuplicateSpanTagId => DuplicateSpanTag,
                    _ => throw new System.InvalidOperationException("Unexpected AutoSpan diagnostic ID.")
                }, diagnostic.GetLocation(input.Right), diagnostic.Name, diagnostic.Remedy));
            }
        });

        var dependencyInjectionAvailable = context.CompilationProvider
            .Select(static (compilation, _) =>
                compilation.GetTypeByMetadataName("Microsoft.Extensions.DependencyInjection.IServiceCollection") != null
                && compilation.GetTypeByMetadataName("Microsoft.Extensions.DependencyInjection.IKeyedServiceProvider") != null)
            .WithTrackingName("AutoSpan.DependencyInjectionAvailable");

        var supportedInterfaces = interfaces.Where(static model => model.Supported);
        var allInterfaces = supportedInterfaces.Collect()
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
            supportedInterfaces.Combine(allInterfaces).WithTrackingName("AutoSpan.Output"),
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
