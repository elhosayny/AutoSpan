using System.Reflection;
using AutoSpan;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

public sealed class OptionalParameterTests
{
    [Fact]
    public void CallerArgumentExpressionIsPreservedForDirectCalls()
    {
        const string source = """
            using AutoSpan;
            using System.Runtime.CompilerServices;
            [Traced] public interface IExpression
            {
                string Capture(int @class, [CallerArgumentExpression("class")] string expression = "");
            }
            public sealed class ExpressionService : IExpression
            {
                public string Capture(int @class, string expression) => expression;
            }
            public static class Consumer
            {
                public static bool Run()
                {
                    var direct = new TracedExpression(new ExpressionService());
                    IExpression viaInterface = direct;
                    return direct.Capture(1 + 2) == "1 + 2" && viaInterface.Capture(1 + 2) == "1 + 2"
                        && direct.Capture(3, "explicit") == "explicit" && viaInterface.Capture(3, "explicit") == "explicit";
                }
            }
            """;
        var options = new CSharpParseOptions(LanguageVersion.CSharp10);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("ExpressionConsumer", new[] { CSharpSyntaxTree.ParseText(source, options) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, generalDiagnosticOption: ReportDiagnostic.Error));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        using var stream = new MemoryStream();
        var result = output.Emit(stream);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        Assert.True((bool)Assembly.Load(stream.ToArray()).GetType("Consumer")!.GetMethod("Run")!.Invoke(null, null)!);
    }

    [Fact]
    public void DirectAndInterfaceCallsPreserveDefaultsAndParamsInCSharp8()
    {
        const string source = """
            #nullable enable
            using AutoSpan;
            using System;
            public enum Choice : ulong { Selected = ulong.MaxValue }
            namespace Demo { public enum NegativeChoice { None = -1 } }
            [Traced] public interface IExample
            {
                string Optional(int n = -7, string text = "a\"b", char c = '\n', Choice choice = Choice.Selected,
                    Choice? nullable = Choice.Selected, decimal amount = 1.25m, double special = double.NaN, object? item = null);
                string Gather(params int[] values);
                long Date([System.Runtime.InteropServices.Optional, System.Runtime.CompilerServices.DateTimeConstant(1L)] DateTime value);
                object Boxed([System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(1)] object value);
                object Small([System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue((byte)2)] object value);
                int Ordered([System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(1)] int first, int second);
                decimal OrderedDecimal([System.Runtime.InteropServices.Optional, System.Runtime.CompilerServices.DecimalConstant(2, 128, 0, 0, 125)] decimal first, int second);
                string Negative(Demo.NegativeChoice value = Demo.NegativeChoice.None, Demo.NegativeChoice? nullable = Demo.NegativeChoice.None);
                bool NullDefault(string value = null!);
                bool GenericNull<T>(T value = default!);
                string Caller([System.Runtime.CompilerServices.CallerMemberName] string member = "", [System.Runtime.CompilerServices.CallerFilePath] string file = "", [System.Runtime.CompilerServices.CallerLineNumber] int line = 0);
                int AttributeOnly([System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(1)] int first, [System.Runtime.InteropServices.Optional] int second);
                string BoxedAfter([System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(1)] int first, [System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(2)] object second);
                long DateAfter([System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(3)] int first, [System.Runtime.InteropServices.Optional, System.Runtime.CompilerServices.DateTimeConstant(7)] DateTime second);
                string Chain([System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(1)] int first, [System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(2)] int second, [System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(3)] object third, params int[] rest);
                int ParamsAfter(int first = 8, params int[] rest);
                string NullBeforeBox([System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(null)] string? first, [System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(2)] object second);
                string EnumBeforeBox([System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(Demo.NegativeChoice.None)] Demo.NegativeChoice first, [System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(2)] object second);
                string CallerBeforeBox([System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(""), System.Runtime.CompilerServices.CallerMemberName] string caller, [System.Runtime.InteropServices.Optional, System.Runtime.InteropServices.DefaultParameterValue(2)] object value);
                void TracedExample(int value = 5);
            }
            public sealed class Example : IExample
            {
                public string Optional(int n, string text, char c, Choice choice, Choice? nullable, decimal amount, double special, object? item)
                    => $"{n}|{text}|{(int)c}|{choice}|{nullable}|{amount}|{double.IsNaN(special)}|{item ?? "null"}";
                public string Gather(params int[] values) => string.Join(",", values);
                public long Date(DateTime value) => value.Ticks;
                public object Boxed(object value) => value;
                public object Small(object value) => value;
                public int Ordered(int first, int second) => first + second;
                public decimal OrderedDecimal(decimal first, int second) => first + second;
                public string Negative(Demo.NegativeChoice value, Demo.NegativeChoice? nullable) => $"{value}|{nullable}";
                public bool NullDefault(string value) => value is null;
                public bool GenericNull<T>(T value) => value is null;
                public string Caller(string member, string file, int line) => $"{member}|{file}|{line}";
                public int AttributeOnly(int first, int second) => first + second;
                public string BoxedAfter(int first, object second) => $"{first}|{second}|{second.GetType().Name}";
                public long DateAfter(int first, DateTime second) => first + second.Ticks;
                public string Chain(int first, int second, object third, params int[] rest) => $"{first}|{second}|{third}|{string.Join(",", rest)}";
                public int ParamsAfter(int first, params int[] rest) => first + rest.Length;
                public string NullBeforeBox(string? first, object second) => $"{first ?? "null"}|{second}";
                public string EnumBeforeBox(Demo.NegativeChoice first, object second) => $"{first}|{second}";
                public string CallerBeforeBox(string caller, object value) => $"{caller}|{value}";
                public void TracedExample(int value) { if (value != 5) throw new Exception(); }
            }
            public static class Consumer
            {
                public static bool Run()
                {
                    var direct = new TracedExample(new Example());
                    IExample viaInterface = direct;
                    return direct.Optional() == viaInterface.Optional() && direct.Optional().StartsWith("-7|a\"b|10|Selected|Selected|")
                        && direct.Optional(42).StartsWith("42|") && viaInterface.Optional(23).StartsWith("23|")
                        && direct.Gather(1, 2) == "1,2" && viaInterface.Gather(3, 4) == "3,4"
                        && direct.Gather(new[] { 5, 6 }) == "5,6"
                        && direct.Date() == 1 && viaInterface.Date() == 1 && direct.Date(new DateTime(99)) == 99 && viaInterface.Date(new DateTime(42)) == 42
                        && direct.Boxed() is int a && a == 1 && viaInterface.Boxed() is int b && b == 1
                        && direct.Small() is byte c && c == 2 && viaInterface.Small() is byte d && d == 2
                        && direct.Boxed("explicit").Equals("explicit") && viaInterface.Boxed(9).Equals(9)
                        && direct.Ordered(2, 3) == 5 && viaInterface.Ordered(4, 5) == 9
                        && direct.Ordered(second: 3) == 4 && viaInterface.Ordered(second: 5) == 6
                        && direct.OrderedDecimal(second: 3) == 1.75m && viaInterface.OrderedDecimal(second: 5) == 3.75m
                        && direct.Negative() == "None|None" && viaInterface.Negative() == "None|None"
                        && direct.NullDefault() && viaInterface.NullDefault()
                        && direct.GenericNull<string>() && viaInterface.GenericNull<string>()
                        && direct.Caller() == viaInterface.Caller() && direct.Caller().StartsWith("Run|Consumer.cs|")
                        && direct.Caller("given", "path", 7) == "given|path|7" && viaInterface.Caller("given", "path", 7) == "given|path|7"
                        && direct.AttributeOnly() == viaInterface.AttributeOnly() && direct.AttributeOnly(2, 3) == 5 && viaInterface.AttributeOnly(4, 5) == 9
                        && direct.BoxedAfter() == "1|2|Int32" && direct.BoxedAfter() == viaInterface.BoxedAfter()
                        && direct.BoxedAfter(second: 6) == "1|6|Int32" && viaInterface.BoxedAfter(4, 5) == "4|5|Int32"
                        && direct.DateAfter() == 10 && direct.DateAfter() == viaInterface.DateAfter()
                        && direct.DateAfter(second: new DateTime(9)) == 12 && viaInterface.DateAfter(1, new DateTime(2)) == 3
                        && direct.Chain() == "1|2|3|" && direct.Chain() == viaInterface.Chain()
                        && direct.Chain(third: 9) == "1|2|9|" && viaInterface.Chain(4, 5, 6, 7, 8) == "4|5|6|7,8"
                        && direct.ParamsAfter() == 8 && viaInterface.ParamsAfter(3, 4, 5) == 5
                        && direct.NullBeforeBox() == "null|2" && direct.NullBeforeBox() == viaInterface.NullBeforeBox()
                        && direct.EnumBeforeBox() == "None|2" && direct.EnumBeforeBox() == viaInterface.EnumBeforeBox()
                        && direct.CallerBeforeBox() == "Run|2" && direct.CallerBeforeBox() == viaInterface.CallerBeforeBox()
                        && direct.Gather() == "" && viaInterface.Gather() == "" && Explicit(viaInterface);
                }
                private static bool Explicit(IExample value) { value.TracedExample(); return true; }
            }
            """;
        var options = new CSharpParseOptions(LanguageVersion.CSharp8);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("OptionalConsumer", new[] { CSharpSyntaxTree.ParseText(source, options, path: "Consumer.cs") }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, generalDiagnosticOption: ReportDiagnostic.Error));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new TracingGenerator().AsSourceGenerator() }, parseOptions: options);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        using var stream = new MemoryStream();
        var result = output.Emit(stream);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        var assembly = Assembly.Load(stream.ToArray());
        Assert.True((bool)assembly.GetType("Consumer")!.GetMethod("Run")!.Invoke(null, null)!);
    }
}
