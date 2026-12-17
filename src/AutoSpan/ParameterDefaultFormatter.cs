using System;
using System.Globalization;
using Microsoft.CodeAnalysis;

namespace AutoSpan;

internal static class ParameterDefaultFormatter
{
    /// <summary>Formats an explicit parameter default as a C# expression.</summary>
    /// <param name="parameter">The parameter or type parameter to analyze.</param>
    /// <returns>A C# expression representing the default.</returns>
    public static string DefaultValue(IParameterSymbol parameter)
    {
        object? value = parameter.ExplicitDefaultValue;
        if (value is null)
        {
            return "default!";
        }

        string literal;
        switch (value)
        {
            case string text:
                literal = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(text, true);
                break;

            case char character:
                literal = Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(character, true);
                break;

            case bool boolean:
                literal = boolean ? "true" : "false";
                break;

            case float number:
                literal = float.IsNaN(number) ? "global::System.Single.NaN" : float.IsPositiveInfinity(number) ? "global::System.Single.PositiveInfinity"
                    : float.IsNegativeInfinity(number) ? "global::System.Single.NegativeInfinity" : number.ToString("R", CultureInfo.InvariantCulture) + "F";
                break;

            case double number:
                literal = double.IsNaN(number) ? "global::System.Double.NaN" : double.IsPositiveInfinity(number) ? "global::System.Double.PositiveInfinity"
                    : double.IsNegativeInfinity(number) ? "global::System.Double.NegativeInfinity" : number.ToString("R", CultureInfo.InvariantCulture) + "D";
                break;

            case decimal number:
                literal = number.ToString(CultureInfo.InvariantCulture) + "M";
                break;

            case ulong number:
                literal = number.ToString(CultureInfo.InvariantCulture) + "UL";
                break;

            case long number:
                literal = number.ToString(CultureInfo.InvariantCulture) + "L";
                break;

            case uint number:
                literal = number.ToString(CultureInfo.InvariantCulture) + "U";
                break;

            case byte number:
                literal = "(byte)" + number.ToString(CultureInfo.InvariantCulture);
                break;

            case sbyte number:
                literal = "(sbyte)" + number.ToString(CultureInfo.InvariantCulture);
                break;

            case short number:
                literal = "(short)" + number.ToString(CultureInfo.InvariantCulture);
                break;

            case ushort number:
                literal = "(ushort)" + number.ToString(CultureInfo.InvariantCulture);
                break;

            default:
                literal = Convert.ToString(value, CultureInfo.InvariantCulture)!;
                break;
        }

        var type = parameter.Type;
        if (type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            type = named.TypeArguments[0];
        }

        return type.TypeKind == TypeKind.Enum ? "(" + SymbolTypeName.Format(type) + ")(" + literal + ")" : literal;
    }

    /// <summary>Formats a parameter default as an attribute declaration.</summary>
    /// <param name="parameter">The parameter or type parameter to analyze.</param>
    /// <returns>The formatted attribute declaration.</returns>
    public static string DefaultAttribute(IParameterSymbol parameter)
    {
        const string optional = "global::System.Runtime.InteropServices.Optional, ";

        if (parameter.ExplicitDefaultValue is decimal number)
        {
            int[] bits = decimal.GetBits(number);
            int scale = (bits[3] >> 16) & 0x7f;
            int sign = (bits[3] & int.MinValue) != 0 ? 128 : 0;

            return optional + "global::System.Runtime.CompilerServices.DecimalConstant(" + scale.ToString(CultureInfo.InvariantCulture)
                + ", " + sign.ToString(CultureInfo.InvariantCulture) + ", " + ((uint)bits[2]).ToString(CultureInfo.InvariantCulture)
                + "U, " + ((uint)bits[1]).ToString(CultureInfo.InvariantCulture) + "U, " + ((uint)bits[0]).ToString(CultureInfo.InvariantCulture) + "U)";
        }

        return optional + "global::System.Runtime.InteropServices.DefaultParameterValue("
            + (parameter.ExplicitDefaultValue == null ? "null" : DefaultValue(parameter)) + ")";
    }
}
