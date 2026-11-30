using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace AutoSpan;

[Generator(LanguageNames.CSharp)]
public sealed class TracingGenerator : IIncrementalGenerator
{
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

        var registrations = interfaces.Collect()
            .WithComparer(ModelCollectionComparer.Instance)
            .Combine(dependencyInjectionAvailable)
            .WithTrackingName("AutoSpan.DependencyInjection");

        context.RegisterSourceOutput(registrations, static (output, input) =>
        {
            if (input.Right && input.Left.Length > 0)
            {
                output.AddSource("AutoSpan.DependencyInjection.g.cs", SourceText.From(
                    DependencyInjectionEmitter.Emit(input.Left), Encoding.UTF8));
            }
        });

        context.RegisterSourceOutput(
            interfaces.WithTrackingName("AutoSpan.Output"),
            static (output, model) =>
                output.AddSource(model.Hint, SourceText.From(DecoratorEmitter.Emit(model), Encoding.UTF8)));
    }
}
