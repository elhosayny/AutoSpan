using System.Linq;
using System.Globalization;
using Microsoft.CodeAnalysis.CSharp;

namespace AutoSpan;

/// <summary>Renders a decorator or an explicit compilation error from an analyzed interface.</summary>
internal static class DecoratorEmitter
{
    /// <summary>Escapes an identifier for use in generated C#.</summary>
    /// <param name="name">The name to use or analyze.</param>
    /// <returns>The escaped identifier.</returns>
    private static string Id(string name) => "@" + name;
    /// <summary>Formats a string as a C# literal.</summary>
    /// <param name="value">The value to format.</param>
    /// <returns>The formatted C# string literal.</returns>
    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);

    /// <summary>Renders the decorator source and any signature or tag errors.</summary>
    /// <param name="model">The interface model to process.</param>
    /// <returns>The generated source text.</returns>
    public static string Emit(InterfaceModel model)
    {
        var source = new SourceWriter();
        source.WriteHeader();
        if (model.NamespaceName.Length != 0)
        {
            source.WriteLine($"namespace {model.NamespaceName}");
            source.WriteLine("{");
            source.Indent();
        }

        if (!model.Supported)
        {
            source.WriteDirective("#error AutoSpan supports non-generic top-level interfaces without inheritance, containing instance methods with by-value parameters, non-ref returns and C# 8-compatible generic constraints. Method type parameters cannot have the decorator's name.");
        }
        else
        {
            for (int i = 0; i < model.InvalidTagCount; i++)
            {
                source.WriteDirective("#error AutoSpan SpanTag requires a supported parameter type and a non-empty tag name.");
            }

            WriteDecorator(source, model);
        }

        if (model.NamespaceName.Length != 0)
        {
            source.Unindent();
            source.WriteLine("}");
        }
        return source.ToString();
    }

    /// <summary>Writes the decorator type, its fields, constructor, and methods.</summary>
    /// <param name="source">The writer receiving the generated source.</param>
    /// <param name="model">The interface model to process.</param>
    private static void WriteDecorator(SourceWriter source, InterfaceModel model)
    {
        string className = Id(model.ClassName);
        string sourceName = UniqueMemberName(model, "Source");
        string innerName = UniqueMemberName(model, "_inner");
        source.WriteLine("/// <summary>Wraps a service and creates an activity for each method call.</summary>");
        source.WriteLine($"{model.Accessibility} sealed class {className} : {model.FullName}");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine($"private static readonly global::System.Diagnostics.ActivitySource {sourceName} = new global::System.Diagnostics.ActivitySource({Literal(model.AssemblyName)});");
        source.WriteLine($"private readonly {model.FullName} {innerName};");
        source.WriteLine();
        source.WriteLine("/// <summary>Creates a tracing decorator for the specified service.</summary>");
        source.WriteLine("/// <param name=\"inner\">The service to decorate.</param>");
        source.WriteLine($"public {className}({model.FullName} inner)");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine($"this.{innerName} = inner ?? throw new global::System.ArgumentNullException(nameof(inner));");
        source.Unindent();
        source.WriteLine("}");

        foreach (var method in model.Methods)
        {
            WriteMethod(source, method, model, sourceName, innerName);
        }

        source.Unindent();
        source.WriteLine("}");
    }

    /// <summary>Writes a forwarding method with activity, tag, and exception handling.</summary>
    /// <param name="source">The writer receiving the generated source.</param>
    /// <param name="method">The method to analyze or render.</param>
    /// <param name="model">The interface model to process.</param>
    /// <param name="sourceName">The generated activity source field name.</param>
    /// <param name="innerName">The generated wrapped-service field name.</param>
    private static void WriteMethod(SourceWriter source, MethodModel method, InterfaceModel model, string sourceName, string innerName)
    {
        bool explicitImplementation = method.Name == model.ClassName;
        string activityName = UniqueName(method, "__autoSpanActivity");
        string exceptionName = UniqueName(method, "__autoSpanException");
        string tagValueName = UniqueName(method, "__autoSpanTagValue");
        string parameters = string.Join(", ", method.Parameters.Select(parameter => (!explicitImplementation && parameter.DateTimeDefaultTicks.HasValue
                ? "[global::System.Runtime.InteropServices.Optional, global::System.Runtime.CompilerServices.DateTimeConstant(" + parameter.DateTimeDefaultTicks.Value.ToString(CultureInfo.InvariantCulture) + "L)] " : "")
            + (!explicitImplementation && parameter.DefaultValueAttribute != null ? "[" + parameter.DefaultValueAttribute + "] " : "")
            + (!explicitImplementation && parameter.CallerInfoAttribute != null ? "[" + parameter.CallerInfoAttribute + "] " : "")
            + (!explicitImplementation && parameter.OptionalWithoutDefault ? "[global::System.Runtime.InteropServices.Optional] " : "")
            + (parameter.IsParams ? "params " : "")
            + parameter.Type + " " + Id(parameter.Name)
            + (!explicitImplementation && parameter.DefaultValueAttribute == null && parameter.DefaultValue != null ? " = " + parameter.DefaultValue : "")));
        string arguments = string.Join(", ", method.Parameters.Select(parameter => Id(parameter.Name)));
        string asyncModifier = method.IsAsync ? "async " : "";
        string typeArguments = method.TypeParameters.Length == 0 ? "" : "<" + string.Join(", ", method.TypeParameters.Select(Id)) + ">";

        source.WriteLine();
        string accessibility = explicitImplementation ? "" : "public ";
        string qualifier = explicitImplementation ? model.FullName + "." : "";
        source.WriteLine("/// <inheritdoc/>");
        source.WriteLine($"{accessibility}{asyncModifier}{method.ReturnType} {qualifier}{Id(method.Name)}{typeArguments}({parameters})");
        if (!explicitImplementation)
        {
            foreach (var constraint in method.Constraints)
            {
                source.WriteLine(constraint);
            }
        }
        else
        {
            foreach (var constraint in method.Constraints)
            {
                int separator = constraint.IndexOf(" : ", System.StringComparison.Ordinal);
                string kind = constraint.Substring(separator + 3).Split(',')[0];
                if (kind == "class" || kind == "struct" || kind == "unmanaged")
                {
                    source.WriteLine(constraint.Substring(0, separator + 3) + (kind == "unmanaged" ? "struct" : kind));
                }
            }
        }

        source.WriteLine("{");
        source.Indent();
        source.WriteLine($"using (var {activityName} = {model.DecoratorType}.{sourceName}.StartActivity({Literal(model.Name + "." + method.Name)}))");
        source.WriteLine("{");
        source.Indent();

        foreach (var parameter in method.Parameters.Where(parameter => parameter.TagName != null))
        {
            source.WriteLine($"if ({activityName} != null && {activityName}.IsAllDataRequested)");
            source.WriteLine("{");
            source.Indent();
            source.WriteLine($"object? {tagValueName} = {Id(parameter.Name)};");
            source.WriteLine($"if ({tagValueName} != null)");
            source.WriteLine("{");
            source.Indent();
            source.WriteLine($"{activityName}.SetTag({Literal(parameter.TagName!)}, {tagValueName});");
            source.Unindent();
            source.WriteLine("}");
            source.Unindent();
            source.WriteLine("}");
        }

        source.WriteLine("try");
        source.WriteLine("{");
        source.Indent();
        string prefix = method.IsAsync ? (method.HasResult ? "return await " : "await ") : (method.ReturnsVoid ? "" : "return ");
        string suffix = method.IsAsync ? ".ConfigureAwait(false)" : "";
        source.WriteLine($"{prefix}this.{innerName}.{Id(method.Name)}{typeArguments}({arguments}){suffix};");
        source.Unindent();
        source.WriteLine("}");
        source.WriteLine($"catch (global::System.Exception {exceptionName})");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine($"if ({activityName} != null)");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine($"{activityName}.SetStatus(global::System.Diagnostics.ActivityStatusCode.Error);");
        source.WriteLine($"{activityName}.SetTag(\"error.type\", {exceptionName}.GetType().FullName);");
        source.Unindent();
        source.WriteLine("}");
        source.WriteLine("throw;");
        source.Unindent();
        source.WriteLine("}");
        source.Unindent();
        source.WriteLine("}");
        source.Unindent();
        source.WriteLine("}");
    }

    /// <summary>Finds a local name that does not collide with method parameters or type parameters.</summary>
    /// <param name="method">The method to analyze or render.</param>
    /// <param name="name">The name to use or analyze.</param>
    /// <returns>A local name that does not collide with method parameters or type parameters.</returns>
    private static string UniqueName(MethodModel method, string name)
    {
        while (method.Parameters.Any(parameter => parameter.Name == name) || method.TypeParameters.Contains(name))
        {
            name += "_";
        }

        return name;
    }

    /// <summary>Finds a field name that does not collide with the decorator or its methods.</summary>
    /// <param name="model">The interface model to process.</param>
    /// <param name="name">The name to use or analyze.</param>
    /// <returns>A field name that does not collide with the decorator or its methods.</returns>
    private static string UniqueMemberName(InterfaceModel model, string name)
    {
        while (name == model.ClassName || model.Methods.Any(method => method.Name == name))
        {
            name += "_";
        }

        return name;
    }
}
