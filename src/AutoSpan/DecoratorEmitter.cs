using System.Linq;
using Microsoft.CodeAnalysis.CSharp;

namespace AutoSpan;

internal static class DecoratorEmitter
{
    private static string Id(string name) => "@" + name;
    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, true);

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
            source.WriteDirective("#error AutoSpan currently supports non-generic top-level interfaces containing only non-generic instance methods with by-value parameters and no inherited interfaces.");
        }
        else
        {
            for (int i = 0; i < model.InvalidTagCount; i++)
                source.WriteDirective("#error AutoSpan SpanTag requires a supported parameter type and a non-empty tag name.");
            WriteDecorator(source, model);
        }

        if (model.NamespaceName.Length != 0)
        {
            source.Unindent();
            source.WriteLine("}");
        }
        return source.ToString();
    }

    private static void WriteDecorator(SourceWriter source, InterfaceModel model)
    {
        string className = Id(model.ClassName);
        source.WriteLine($"{model.Accessibility} sealed class {className} : {model.FullName}");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine($"private static readonly global::System.Diagnostics.ActivitySource Source = new global::System.Diagnostics.ActivitySource({Literal(model.AssemblyName)});");
        source.WriteLine($"private readonly {model.FullName} _inner;");
        source.WriteLine();
        source.WriteLine($"public {className}({model.FullName} inner)");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine("_inner = inner ?? throw new global::System.ArgumentNullException(nameof(inner));");
        source.Unindent();
        source.WriteLine("}");

        foreach (var method in model.Methods) WriteMethod(source, method, model.Name, model.ClassName);

        source.Unindent();
        source.WriteLine("}");
    }

    private static void WriteMethod(SourceWriter source, MethodModel method, string interfaceName, string className)
    {
        string activityName = UniqueName(method, "__autoSpanActivity");
        string exceptionName = UniqueName(method, "__autoSpanException");
        string tagValueName = UniqueName(method, "__autoSpanTagValue");
        string parameters = string.Join(", ", method.Parameters.Select(parameter => parameter.Type + " " + Id(parameter.Name)));
        string arguments = string.Join(", ", method.Parameters.Select(parameter => Id(parameter.Name)));
        string asyncModifier = method.IsAsync ? "async " : "";

        source.WriteLine();
        source.WriteLine($"public {asyncModifier}{method.ReturnType} {Id(method.Name)}({parameters})");
        source.WriteLine("{");
        source.Indent();
        source.WriteLine($"using (var {activityName} = {Id(className)}.Source.StartActivity({Literal(interfaceName + "." + method.Name)}))");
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
        source.WriteLine($"{prefix}this._inner.{Id(method.Name)}({arguments}){suffix};");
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

    private static string UniqueName(MethodModel method, string name)
    {
        while (method.Parameters.Any(parameter => parameter.Name == name)) name += "_";
        return name;
    }
}
