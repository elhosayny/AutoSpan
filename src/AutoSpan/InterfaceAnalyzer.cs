using System;
using System.Collections.Immutable;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;

namespace AutoSpan;

/// <summary>Converts a traced interface symbol into a value-only model for incremental generation.</summary>
internal static class InterfaceAnalyzer
{
    private const string SkipTracingAttributeName = "AutoSpan.SkipTracingAttribute";
    private const string SpanKindAttributeName = "AutoSpan.SpanKindAttribute";
    private const string SpanNameAttributeName = "AutoSpan.SpanNameAttribute";
    private const string TaskTypeName = "System.Threading.Tasks.Task";
    private const string GenericTaskTypeName = "System.Threading.Tasks.Task<TResult>";
    private const string ValueTaskTypeName = "System.Threading.Tasks.ValueTask";
    private const string GenericValueTaskTypeName = "System.Threading.Tasks.ValueTask<TResult>";

    /// <summary>Validates an interface and captures the values needed for generation.</summary>
    /// <param name="symbol">The interface symbol to analyze.</param>
    /// <returns>The value model and any diagnostics found during analysis.</returns>
    public static InterfaceAnalysis Analyze(INamedTypeSymbol symbol)
    {
        string fullName = symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string name = symbol.Name;
        string className = "Traced" + (name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1])
            ? name.Substring(1) : name);
        string namespaceName = symbol.ContainingNamespace.IsGlobalNamespace ? "" : symbol.ContainingNamespace.ToDisplayString();

        var diagnostics = ImmutableArray.CreateBuilder<GeneratorDiagnostic>();
        var methods = ImmutableArray.CreateBuilder<MethodModel>();
        var properties = ImmutableArray.CreateBuilder<(string Name, string Type, string? PropertyFlow, string? ReturnFlow)>();
        string? interfaceRemedy = symbol.ContainingType != null ? "move it to namespace scope"
            : symbol.Arity != 0 ? "use a non-generic interface"
            : symbol.AllInterfaces.Length != 0 ? "declare the traced methods on an interface without base interfaces"
            : null;

        if (interfaceRemedy != null)
        {
            diagnostics.Add(new GeneratorDiagnostic("AS0002", name, interfaceRemedy, SourceLocation(symbol)));
        }
        else
        {
            foreach (var member in symbol.GetMembers())
            {
                if (member is IMethodSymbol accessor && accessor.AssociatedSymbol != null)
                {
                    continue;
                }

                if (member is IPropertySymbol property)
                {
                    string? remedy = PropertyRemedy(property);
                    if (remedy != null)
                    {
                        diagnostics.Add(new GeneratorDiagnostic("AS0003", property.Name, remedy, SourceLocation(property)));
                    }
                    else
                    {
                        properties.Add((property.Name, SymbolTypeName.Format(property.Type),
                            FlowAttribute(property.GetAttributes()), FlowAttribute(property.GetMethod!.GetReturnTypeAttributes())));
                    }
                    continue;
                }

                if (member is not IMethodSymbol method || method.MethodKind != MethodKind.Ordinary)
                {
                    diagnostics.Add(new GeneratorDiagnostic("AS0003", member.Name,
                        "use an ordinary instance method instead", SourceLocation(member)));
                    continue;
                }

                if (method.IsStatic || method.ReturnsByRef || method.ReturnsByRefReadonly)
                {
                    diagnostics.Add(new GeneratorDiagnostic("AS0003", method.Name,
                        method.IsStatic ? "use an instance method" : "return by value instead of by reference", SourceLocation(method)));
                    continue;
                }

                int diagnosticCount = diagnostics.Count;
                foreach (var parameter in method.Parameters.Where(parameter => parameter.RefKind != RefKind.None))
                {
                    diagnostics.Add(new GeneratorDiagnostic("AS0003", parameter.Name,
                        "pass this parameter by value", SourceLocation(parameter)));
                }

                foreach (var parameter in method.TypeParameters)
                {
                    if (parameter.Name == className)
                    {
                        diagnostics.Add(new GeneratorDiagnostic("AS0003", parameter.Name,
                            "rename this type parameter so it does not match the generated decorator name", SourceLocation(parameter)));
                    }
                    else if (HasUnsupportedConstraints(parameter))
                    {
                        diagnostics.Add(new GeneratorDiagnostic("AS0003", parameter.Name,
                            "use constraints that are supported in C# 8", SourceLocation(parameter)));
                    }
                }

                if (diagnosticCount != diagnostics.Count)
                {
                    continue;
                }

                bool skipTracing = method.GetAttributes().Any(attribute =>
                    attribute.AttributeClass?.ToDisplayString() == SkipTracingAttributeName);
                var parameters = ParameterAnalyzer.Analyze(method, skipTracing, diagnostics);
                string? activityName = GetActivityName(method, diagnostics);
                string? activityKind = GetActivityKind(method, diagnostics);

                var namedType = method.ReturnType as INamedTypeSymbol;
                string definition = namedType?.OriginalDefinition.ToDisplayString() ?? "";
                bool isAsync = definition == TaskTypeName || definition == GenericTaskTypeName
                    || definition == ValueTaskTypeName || definition == GenericValueTaskTypeName;

                methods.Add(new MethodModel(method.Name, SymbolTypeName.Format(method.ReturnType), isAsync,
                    isAsync && namedType!.TypeArguments.Length == 1, method.ReturnsVoid, parameters,
                    method.TypeParameters.Select(parameter => parameter.Name).ToImmutableArray(),
                    method.TypeParameters.Select(Constraint).Where(value => value.Length != 0).ToImmutableArray(), activityName, skipTracing, activityKind));
            }
        }

        using var hash = SHA256.Create();
        string hint = "AutoSpan." + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(fullName))).Replace("-", "") + ".g.cs";

        bool supported = !diagnostics.Any(diagnostic => diagnostic.BlocksGeneration);
        var model = new InterfaceModel(hint, fullName, name, className, namespaceName, symbol.ContainingAssembly.Name,
            symbol.DeclaredAccessibility == Accessibility.Public ? "public" : "internal", supported,
            supported ? methods.ToImmutable() : ImmutableArray<MethodModel>.Empty,
            supported ? properties.ToImmutable() : ImmutableArray<(string, string, string?, string?)>.Empty);
        return new InterfaceAnalysis(model, diagnostics.ToImmutable());
    }

    private static string? FlowAttribute(ImmutableArray<AttributeData> attributes) =>
        attributes.Select(a => a.AttributeClass?.ToDisplayString()).FirstOrDefault(name =>
            name is "System.Diagnostics.CodeAnalysis.MaybeNullAttribute" or "System.Diagnostics.CodeAnalysis.NotNullAttribute");

    private static string? PropertyRemedy(IPropertySymbol property) =>
        property.IsIndexer ? "replace the indexer with an ordinary instance method"
        : property.IsStatic ? "use an instance property"
        : property.SetMethod != null || property.GetMethod == null ? "use a get-only property without set or init"
        : property.DeclaredAccessibility != Accessibility.Public || property.GetMethod.DeclaredAccessibility != Accessibility.Public
            ? "use a public property with a public getter"
        : !property.GetMethod.IsAbstract ? "declare an abstract getter without a default implementation"
        : property.RefKind != RefKind.None ? "return by value instead of by reference"
        : RequiresUnsafe(property.Type) ? "use a property type that does not require unsafe code"
        : null;

    private static bool RequiresUnsafe(ITypeSymbol type) => type switch
    {
        IPointerTypeSymbol or IFunctionPointerTypeSymbol => true,
        IArrayTypeSymbol array => RequiresUnsafe(array.ElementType),
        INamedTypeSymbol named => named.TypeArguments.Any(RequiresUnsafe)
            || (named.ContainingType != null && RequiresUnsafe(named.ContainingType)),
        _ => false
    };

    /// <summary>Reads the optional compile-time activity name and validates it at the annotation.</summary>
    private static string? GetActivityName(IMethodSymbol method, ImmutableArray<GeneratorDiagnostic>.Builder diagnostics)
    {
        var attribute = method.GetAttributes().FirstOrDefault(candidate =>
            candidate.AttributeClass?.ToDisplayString() == SpanNameAttributeName);
        if (attribute == null)
        {
            return null;
        }

        var arguments = attribute.ConstructorArguments;
        string? value = arguments.Length == 1 && arguments[0].Kind == TypedConstantKind.Primitive
            ? arguments[0].Value as string : null;
        if (string.IsNullOrWhiteSpace(value))
        {
            var location = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? SourceLocation(method);
            diagnostics.Add(new GeneratorDiagnostic("AS0005", method.Name,
                "supply a non-empty, non-whitespace activity name or remove the annotation to use the default", location));
            return null;
        }

        return value;
    }

    /// <summary>Reads and validates the optional activity kind without a runtime tracing dependency.</summary>
    private static string? GetActivityKind(IMethodSymbol method, ImmutableArray<GeneratorDiagnostic>.Builder diagnostics)
    {
        var attribute = method.GetAttributes().FirstOrDefault(candidate =>
            candidate.AttributeClass?.ToDisplayString() == SpanKindAttributeName);
        if (attribute == null)
        {
            return null;
        }

        var arguments = attribute.ConstructorArguments;
        string? kind = arguments.Length == 1 && arguments[0].Kind == TypedConstantKind.Enum
            ? arguments[0].Value switch
            {
                0 => "Internal",
                1 => "Server",
                2 => "Client",
                3 => "Producer",
                4 => "Consumer",
                _ => null
            }
            : null;
        if (kind == null)
        {
            var location = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? SourceLocation(method);
            diagnostics.Add(new GeneratorDiagnostic("AS0006", method.Name,
                "use ActivityKind.Internal, Server, Client, Producer, or Consumer", location));
        }

        return kind;
    }

    /// <summary>Finds the first source declaration for a symbol.</summary>
    private static Location? SourceLocation(ISymbol symbol) => symbol.Locations.FirstOrDefault(location => location.IsInSource);

    /// <summary>Detects constraints that cannot be emitted for the supported C# language version.</summary>
    /// <param name="parameter">The parameter or type parameter to analyze.</param>
    /// <returns>True when the parameter uses an unsupported constraint.</returns>
    private static bool HasUnsupportedConstraints(ITypeParameterSymbol parameter) =>
        parameter.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax().Parent is Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax method
            && method.ConstraintClauses.Any(clause => clause.Name.Identifier.ValueText == parameter.Name
                && clause.Constraints.Any(constraint => constraint.ToString().StartsWith("allows ", StringComparison.Ordinal))));

    /// <summary>Formats the supported constraints of a method type parameter.</summary>
    /// <param name="parameter">The parameter or type parameter to analyze.</param>
    /// <returns>The formatted constraint clause, or an empty string when there is none.</returns>
    private static string Constraint(ITypeParameterSymbol parameter)
    {
        var constraints = new List<string>();

        if (parameter.HasUnmanagedTypeConstraint)
        {
            constraints.Add("unmanaged");
        }
        else if (parameter.HasValueTypeConstraint)
        {
            constraints.Add("struct");
        }
        else if (parameter.HasReferenceTypeConstraint)
        {
            constraints.Add(parameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class");
        }
        else if (parameter.HasNotNullConstraint)
        {
            constraints.Add("notnull");
        }

        constraints.AddRange(parameter.ConstraintTypes.Select(SymbolTypeName.Format));
        if (parameter.HasConstructorConstraint)
        {
            constraints.Add("new()");
        }

        return constraints.Count == 0 ? "" : "where @" + parameter.Name + " : " + string.Join(", ", constraints);
    }
}
