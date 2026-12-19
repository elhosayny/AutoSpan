using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace AutoSpan;

/// <summary>Analyzes tag opt-in and parameter declaration metadata for generated methods.</summary>
internal static class ParameterAnalyzer
{
    private const string SpanTagAttributeName = "AutoSpan.SpanTagAttribute";
    private const string CallerArgumentExpressionAttributeName = "System.Runtime.CompilerServices.CallerArgumentExpressionAttribute";
    private const string CallerMemberNameAttributeName = "System.Runtime.CompilerServices.CallerMemberNameAttribute";
    private const string CallerFilePathAttributeName = "System.Runtime.CompilerServices.CallerFilePathAttribute";
    private const string CallerLineNumberAttributeName = "System.Runtime.CompilerServices.CallerLineNumberAttribute";

    /// <summary>Captures parameter declarations and reports invalid tag annotations.</summary>
    /// <param name="method">The method whose parameters are analyzed.</param>
    /// <param name="skipTracing">Whether the method forwards directly without recording tags.</param>
    /// <param name="diagnostics">Receives diagnostics for invalid or duplicate tags.</param>
    /// <returns>Parameter models in declaration order.</returns>
    public static ImmutableArray<ParameterModel> Analyze(IMethodSymbol method, bool skipTracing, ImmutableArray<GeneratorDiagnostic>.Builder diagnostics)
    {
        var parameters = ImmutableArray.CreateBuilder<ParameterModel>();
        var attributeDefaults = SelectAttributeDefaults(method);
        HashSet<string>? tagNames = null;

        foreach (var parameter in method.Parameters)
        {
            var tag = parameter.GetAttributes().FirstOrDefault(attribute =>
                attribute.AttributeClass?.ToDisplayString() == SpanTagAttributeName);
            string? tagName = null;

            if (tag != null)
            {
                bool validType = IsSupportedTagType(parameter.Type);
                tagName = tag.ConstructorArguments.Length == 0 ? parameter.Name : tag.ConstructorArguments[0].Value as string ?? "";
                if (!validType || tagName.Length == 0)
                {
                    string remedy = !validType
                        ? "use string, bool, int, long, double or a nullable supported type, or remove [SpanTag]"
                        : "use a non-empty tag name or use [SpanTag] to use the parameter name";
                    diagnostics.Add(new GeneratorDiagnostic("AS0004", parameter.Name, remedy, TagLocation(tag, parameter)));
                    tagName = null;
                }
                else if (!skipTracing)
                {
                    tagNames ??= new HashSet<string>(StringComparer.Ordinal);
                    if (!tagNames.Add(tagName))
                    {
                        diagnostics.Add(new GeneratorDiagnostic(GeneratorDiagnostic.DuplicateSpanTagId, tagName,
                            "use a distinct [SpanTag] name to avoid overwriting an earlier value", TagLocation(tag, parameter)));
                    }
                }
            }

            var dateTimeDefault = parameter.HasExplicitDefaultValue && parameter.ExplicitDefaultValue is DateTime dateTime
                ? (long?)dateTime.Ticks : null;

            parameters.Add(new ParameterModel(
                parameter.Name,
                SymbolTypeName.Format(parameter.Type),
                tagName,
                parameter.IsParams,
                parameter.HasExplicitDefaultValue && !dateTimeDefault.HasValue ? ParameterDefaultFormatter.DefaultValue(parameter) : null,
                dateTimeDefault,
                attributeDefaults[parameter.Ordinal] ? ParameterDefaultFormatter.DefaultAttribute(parameter) : null,
                CallerInfoAttribute(parameter),
                parameter.IsOptional && !parameter.HasExplicitDefaultValue));
        }

        return parameters.ToImmutable();
    }

    private static Location? TagLocation(AttributeData tag, IParameterSymbol parameter) =>
        tag.ApplicationSyntaxReference?.GetSyntax().GetLocation()
        ?? parameter.Locations.FirstOrDefault(candidate => candidate.IsInSource);

    /// <summary>Selects defaults that must be emitted as attributes to preserve parameter ordering.</summary>
    /// <param name="method">The method to analyze or render.</param>
    /// <returns>A flag for each parameter indicating whether its default uses attributes.</returns>
    private static bool[] SelectAttributeDefaults(IMethodSymbol method)
    {
        var result = new bool[method.Parameters.Length];
        bool laterParameterWithoutInitializer = false;

        for (int i = method.Parameters.Length - 1; i >= 0; i--)
        {
            var parameter = method.Parameters[i];
            bool hasDefault = parameter.HasExplicitDefaultValue;
            object? value = hasDefault ? parameter.ExplicitDefaultValue : null;
            bool dateTimeDefault = value is DateTime;
            bool boxedDefault = parameter.Type.SpecialType == SpecialType.System_Object && value != null;

            result[i] = hasDefault && !dateTimeDefault && (boxedDefault || laterParameterWithoutInitializer);

            if (!parameter.IsParams && (!hasDefault || dateTimeDefault || result[i]))
            {
                laterParameterWithoutInitializer = true;
            }
        }

        return result;
    }

    /// <summary>Formats a supported caller information attribute, if present.</summary>
    /// <param name="parameter">The parameter or type parameter to analyze.</param>
    /// <returns>The formatted attribute, or null when no supported attribute is present.</returns>
    private static string? CallerInfoAttribute(IParameterSymbol parameter)
    {
        foreach (var attribute in parameter.GetAttributes())
        {
            string? name = attribute.AttributeClass?.ToDisplayString();

            if (name == CallerArgumentExpressionAttributeName
                && attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is string parameterName)
            {
                return "global::" + name + "(" + Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(parameterName, true) + ")";
            }

            if (name == CallerMemberNameAttributeName
                || name == CallerFilePathAttributeName
                || name == CallerLineNumberAttributeName)
            {
                return "global::" + name;
            }
        }

        return null;
    }

    /// <summary>Checks whether a parameter type can be recorded as a span tag.</summary>
    /// <param name="type">The parameter or symbol type to inspect.</param>
    /// <returns>True when the type is supported for span tags.</returns>
    private static bool IsSupportedTagType(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            type = named.TypeArguments[0];
        }

        return type.SpecialType == SpecialType.System_String || type.SpecialType == SpecialType.System_Boolean
            || type.SpecialType == SpecialType.System_Int32 || type.SpecialType == SpecialType.System_Int64
            || type.SpecialType == SpecialType.System_Double;
    }
}
