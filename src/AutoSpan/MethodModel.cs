using System;
using System.Collections.Immutable;
using System.Linq;

namespace AutoSpan;

internal readonly struct MethodModel : IEquatable<MethodModel>
{
    public MethodModel(string name, string returnType, bool isAsync, bool hasResult, bool returnsVoid, ImmutableArray<ParameterModel> parameters)
    {
        Name = name;
        ReturnType = returnType;
        IsAsync = isAsync;
        HasResult = hasResult;
        ReturnsVoid = returnsVoid;
        Parameters = parameters;
    }

    public string Name { get; }
    public string ReturnType { get; }
    public bool IsAsync { get; }
    public bool HasResult { get; }
    public bool ReturnsVoid { get; }
    public ImmutableArray<ParameterModel> Parameters { get; }
    public bool Equals(MethodModel other) => Name == other.Name && ReturnType == other.ReturnType
        && IsAsync == other.IsAsync && HasResult == other.HasResult && ReturnsVoid == other.ReturnsVoid
        && Parameters.SequenceEqual(other.Parameters);
    public override bool Equals(object? obj) => obj is MethodModel other && Equals(other);
    public override int GetHashCode()
    {
        int hash = Name.GetHashCode();
        foreach (var parameter in Parameters) hash = unchecked(hash * 397 ^ parameter.GetHashCode());
        return hash;
    }
}
