using System;
using System.Collections.Immutable;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;

namespace AutoSpan;

internal static class InterfaceAnalyzer
{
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
                var parameters = ImmutableArray.CreateBuilder<ParameterModel>();
                foreach (var parameter in method.Parameters)
                {
                    var tag = parameter.GetAttributes().FirstOrDefault(attribute =>
                        attribute.AttributeClass?.ToDisplayString() == "AutoSpan.SpanTagAttribute");
                    string? tagName = null;
                    if (tag != null)
                    {
                        bool validType = IsSupportedTagType(parameter.Type);
                        tagName = tag.ConstructorArguments.Length == 0 ? parameter.Name : tag.ConstructorArguments[0].Value as string ?? "";
                        if (!validType || tagName.Length == 0) invalidTagCount++;
                        if (!validType) tagName = null;
                    }
                    parameters.Add(new ParameterModel(parameter.Name, TypeName(parameter.Type), tagName));
                }

                var namedType = method.ReturnType as INamedTypeSymbol;
                string definition = namedType?.OriginalDefinition.ToDisplayString() ?? "";
                bool isAsync = definition == "System.Threading.Tasks.Task" || definition == "System.Threading.Tasks.Task<TResult>"
                    || definition == "System.Threading.Tasks.ValueTask" || definition == "System.Threading.Tasks.ValueTask<TResult>";
                methods.Add(new MethodModel(method.Name, TypeName(method.ReturnType), isAsync,
                    isAsync && namedType!.TypeArguments.Length == 1, method.ReturnsVoid, parameters.ToImmutable(),
                    method.TypeParameters.Select(parameter => parameter.Name).ToImmutableArray(),
                    method.TypeParameters.Select(Constraint).Where(value => value.Length != 0).ToImmutableArray()));
            }
        }

        using var hash = SHA256.Create();
        string hint = "AutoSpan." + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(fullName))).Replace("-", "") + ".g.cs";
        return new InterfaceModel(hint, fullName, name, className, namespaceName, symbol.ContainingAssembly.Name,
            symbol.DeclaredAccessibility == Accessibility.Public ? "public" : "internal", supported, invalidTagCount, methods.ToImmutable());
    }

    private static string TypeName(ITypeSymbol type) => type.ToDisplayString(
        SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
            | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
            | SymbolDisplayMiscellaneousOptions.UseSpecialTypes));

    private static bool HasUnsupportedConstraints(ITypeParameterSymbol parameter) =>
        parameter.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax().Parent is Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax method
            && method.ConstraintClauses.Any(clause => clause.Name.Identifier.ValueText == parameter.Name
                && clause.Constraints.Any(constraint => constraint.ToString().StartsWith("allows ", StringComparison.Ordinal))));

    private static string Constraint(ITypeParameterSymbol parameter)
    {
        var constraints = new List<string>();
        if (parameter.HasUnmanagedTypeConstraint) constraints.Add("unmanaged");
        else if (parameter.HasValueTypeConstraint) constraints.Add("struct");
        else if (parameter.HasReferenceTypeConstraint)
            constraints.Add(parameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class");
        else if (parameter.HasNotNullConstraint) constraints.Add("notnull");
        constraints.AddRange(parameter.ConstraintTypes.Select(TypeName));
        if (parameter.HasConstructorConstraint) constraints.Add("new()");
        return constraints.Count == 0 ? "" : "where @" + parameter.Name + " : " + string.Join(", ", constraints);
    }

    private static bool IsSupportedTagType(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            type = named.TypeArguments[0];
        return type.SpecialType == SpecialType.System_String || type.SpecialType == SpecialType.System_Boolean
            || type.SpecialType == SpecialType.System_Int32 || type.SpecialType == SpecialType.System_Int64
            || type.SpecialType == SpecialType.System_Double;
    }
}
