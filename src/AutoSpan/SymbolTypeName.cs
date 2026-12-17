using Microsoft.CodeAnalysis;

namespace AutoSpan;

internal static class SymbolTypeName
{
    /// <summary>Formats a type as a qualified C# name for generated source.</summary>
    /// <param name="type">The parameter or symbol type to inspect.</param>
    /// <returns>The qualified C# type name.</returns>
    public static string Format(ITypeSymbol type) => type.ToDisplayString(
        SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier
            | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
            | SymbolDisplayMiscellaneousOptions.UseSpecialTypes));
}
