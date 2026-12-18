using System.Collections.Immutable;
using AutoSpan;
using Xunit;

public sealed class GeneratorModelTests
{
    [Fact]
    public void ParameterDefaultsAndParamsAffectEquality()
    {
        var original = new ParameterModel("value", "int[]", null, true, "default");
        var equal = new ParameterModel("value", "int[]", null, true, "default");
        Assert.Equal(original, equal);
        Assert.Equal(original.GetHashCode(), equal.GetHashCode());
        Assert.NotEqual(original, new ParameterModel("value", "int[]", null, false, "default"));
        Assert.NotEqual(original, new ParameterModel("value", "int[]", null, true, null));
        Assert.NotEqual(original, new ParameterModel("value", "int[]", null, true, "default", 1));
        Assert.NotEqual(original, new ParameterModel("value", "int[]", null, true, "default", null, "attribute"));
        Assert.NotEqual(original, new ParameterModel("value", "int[]", null, true, "default", null, null, "caller"));
        Assert.NotEqual(original, new ParameterModel("value", "int[]", null, true, "default", null, null, null, true));
    }
    [Fact]
    public void IndependentlyBuiltModelsCompareByValue()
    {
        var first = Create("order.type", "string", "Place");
        var second = Create("order.type", "string", "Place");

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, Create("different", "string", "Place"));
        Assert.NotEqual(first, Create("order.type", "int", "Place"));
        Assert.NotEqual(first, Create("order.type", "string", "Cancel"));
        Assert.NotEqual(first, Create(null, "string", "Place"));
    }

    [Fact]
    public void MethodAndParameterOrderAffectsEquality()
    {
        var first = new ParameterModel("first", "int", null);
        var second = new ParameterModel("second", "int", null);
        var one = new MethodModel("One", "void", false, false, true, ImmutableArray.Create(first, second));
        var reversed = new MethodModel("One", "void", false, false, true, ImmutableArray.Create(second, first));
        var two = new MethodModel("Two", "void", false, false, true, ImmutableArray<ParameterModel>.Empty);

        Assert.NotEqual(one, reversed);
        Assert.NotEqual(Interface(ImmutableArray.Create(one, two)), Interface(ImmutableArray.Create(two, one)));
    }

    [Fact]
    public void GenericParametersAndConstraintsAffectEquality()
    {
        MethodModel Create(string name, string constraint) => new("M", "void", false, false, true,
            ImmutableArray<ParameterModel>.Empty, ImmutableArray.Create(name), ImmutableArray.Create(constraint));
        Assert.Equal(Create("T", "where @T : class"), Create("T", "where @T : class"));
        Assert.NotEqual(Create("T", "where @T : class"), Create("U", "where @T : class"));
        Assert.NotEqual(Create("T", "where @T : class"), Create("T", "where @T : struct"));
    }

    private static InterfaceModel Create(string? tag, string type, string method) => Interface(ImmutableArray.Create(
        new MethodModel(method, "void", false, false, true, ImmutableArray.Create(new ParameterModel("value", type, tag)))));

    private static InterfaceModel Interface(ImmutableArray<MethodModel> methods) =>
        new("hint", "global::IOrder", "IOrder", "TracedOrder", "", "Example", "public", true, methods, []);
}
