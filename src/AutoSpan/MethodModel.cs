using System;
using System.Collections.Immutable;
using System.Linq;

namespace AutoSpan;

internal readonly struct MethodModel : IEquatable<MethodModel>
{
    public MethodModel(string name, string returnType, bool isAsync, bool hasResult, bool returnsVoid, ImmutableArray<ParameterModel> parameters, ImmutableArray<string> typeParameters = default, ImmutableArray<string> constraints = default)
    {
        Name = name;
        ReturnType = returnType;
        IsAsync = isAsync;
        HasResult = hasResult;
        ReturnsVoid = returnsVoid;
        Parameters = parameters;
        TypeParameters = typeParameters.IsDefault ? ImmutableArray<string>.Empty : typeParameters;
        Constraints = constraints.IsDefault ? ImmutableArray<string>.Empty : constraints;
    }

    public string Name { get; }
    public string ReturnType { get; }
    public bool IsAsync { get; }
    public bool HasResult { get; }
    public bool ReturnsVoid { get; }
    public ImmutableArray<ParameterModel> Parameters { get; }
    public ImmutableArray<string> TypeParameters { get; }
    public ImmutableArray<string> Constraints { get; }
    public bool Equals(MethodModel other) => Name == other.Name && ReturnType == other.ReturnType
        && IsAsync == other.IsAsync && HasResult == other.HasResult && ReturnsVoid == other.ReturnsVoid
        && Parameters.SequenceEqual(other.Parameters) && TypeParameters.SequenceEqual(other.TypeParameters)
        && Constraints.SequenceEqual(other.Constraints);
    public override bool Equals(object? obj) => obj is MethodModel other && Equals(other);
    public override int GetHashCode()
    {
        int hash = Name.GetHashCode();
        foreach (var parameter in Parameters)
        {
            hash = unchecked(hash * 397 ^ parameter.GetHashCode());
        }

        foreach (var parameter in TypeParameters)
        {
            hash = unchecked(hash * 397 ^ parameter.GetHashCode());
        }

        foreach (var constraint in Constraints)
        {
            hash = unchecked(hash * 397 ^ constraint.GetHashCode());
        }

        return hash;
    }
}
