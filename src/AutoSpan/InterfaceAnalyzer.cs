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
    private const string TaskTypeName = "System.Threading.Tasks.Task";
    private const string GenericTaskTypeName = "System.Threading.Tasks.Task<TResult>";
    private const string ValueTaskTypeName = "System.Threading.Tasks.ValueTask";
    private const string GenericValueTaskTypeName = "System.Threading.Tasks.ValueTask<TResult>";

    /// <summary>Validates an interface and captures the values needed for generation.</summary>
    /// <param name="symbol">The interface symbol to analyze.</param>
    /// <returns>A value model describing the interface and its supported methods.</returns>
    public static InterfaceModel Analyze(INamedTypeSymbol symbol)
    {
        string fullName = symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        string name = symbol.Name;
        string className = "Traced" + (name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1])
            ? name.Substring(1) : name);
        string namespaceName = symbol.ContainingNamespace.IsGlobalNamespace ? "" : symbol.ContainingNamespace.ToDisplayString();

        bool supported = symbol.ContainingType is null && symbol.Arity == 0 && symbol.AllInterfaces.Length == 0
            && symbol.GetMembers().All(member => member is IMethodSymbol method
                && method.MethodKind == MethodKind.Ordinary && !method.IsStatic
                && !method.ReturnsByRef && !method.ReturnsByRefReadonly
                && method.Parameters.All(parameter => parameter.RefKind == RefKind.None)
                && method.TypeParameters.All(parameter => parameter.Name != className && !HasUnsupportedConstraints(parameter)));

        int invalidTagCount = 0;
        var methods = ImmutableArray.CreateBuilder<MethodModel>();

        if (supported)
        {
            foreach (var method in symbol.GetMembers().OfType<IMethodSymbol>())
            {
                var parameters = ParameterAnalyzer.Analyze(method, out int methodInvalidTagCount);
                invalidTagCount += methodInvalidTagCount;

                var namedType = method.ReturnType as INamedTypeSymbol;
                string definition = namedType?.OriginalDefinition.ToDisplayString() ?? "";
                bool isAsync = definition == TaskTypeName || definition == GenericTaskTypeName
                    || definition == ValueTaskTypeName || definition == GenericValueTaskTypeName;

                methods.Add(new MethodModel(method.Name, SymbolTypeName.Format(method.ReturnType), isAsync,
                    isAsync && namedType!.TypeArguments.Length == 1, method.ReturnsVoid, parameters,
                    method.TypeParameters.Select(parameter => parameter.Name).ToImmutableArray(),
                    method.TypeParameters.Select(Constraint).Where(value => value.Length != 0).ToImmutableArray()));
            }
        }

        using var hash = SHA256.Create();
        string hint = "AutoSpan." + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(fullName))).Replace("-", "") + ".g.cs";

        return new InterfaceModel(hint, fullName, name, className, namespaceName, symbol.ContainingAssembly.Name,
            symbol.DeclaredAccessibility == Accessibility.Public ? "public" : "internal", supported, invalidTagCount, methods.ToImmutable());
    }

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
