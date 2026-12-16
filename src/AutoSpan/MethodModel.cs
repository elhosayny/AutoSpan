using System;
using System.Collections.Immutable;
using System.Linq;

namespace AutoSpan;

internal readonly struct MethodModel : IEquatable<MethodModel>
{
    /// <summary>Creates a value model for a method signature and its return behavior.</summary>
    /// <param name="name">The name to use or analyze.</param>
    /// <param name="returnType">The formatted return type.</param>
    /// <param name="isAsync">Whether the return type is a supported asynchronous form.</param>
    /// <param name="hasResult">Whether the asynchronous return type has a result.</param>
    /// <param name="returnsVoid">Whether the method returns void.</param>
    /// <param name="parameters">The method parameters in declaration order.</param>
    /// <param name="typeParameters">The method type parameter names.</param>
    /// <param name="constraints">The formatted generic constraints.</param>
    /// <param name="activityNameOverride">The custom activity name, or null to use the default.</param>
    /// <param name="skipTracing">Whether to forward the call without creating an activity.</param>
    /// <param name="activityKind">The configured activity kind member, or null to use the default.</param>
    public MethodModel(string name, string returnType, bool isAsync, bool hasResult, bool returnsVoid, ImmutableArray<ParameterModel> parameters, ImmutableArray<string> typeParameters = default, ImmutableArray<string> constraints = default, string? activityNameOverride = null, bool skipTracing = false, string? activityKind = null)
    {
        Name = name;
        ActivityNameOverride = activityNameOverride;
        SkipTracing = skipTracing;
        ActivityKind = activityKind;
        ReturnType = returnType;
        IsAsync = isAsync;
        HasResult = hasResult;
        ReturnsVoid = returnsVoid;
        Parameters = parameters;
        TypeParameters = typeParameters.IsDefault ? ImmutableArray<string>.Empty : typeParameters;
        Constraints = constraints.IsDefault ? ImmutableArray<string>.Empty : constraints;
    }

    public string Name { get; }
    public string? ActivityNameOverride { get; }
    public bool SkipTracing { get; }
    public string? ActivityKind { get; }
    public string ReturnType { get; }
    public bool IsAsync { get; }
    public bool HasResult { get; }
    public bool ReturnsVoid { get; }
    public ImmutableArray<ParameterModel> Parameters { get; }
    public ImmutableArray<string> TypeParameters { get; }
    public ImmutableArray<string> Constraints { get; }
    /// <summary>Compares the method signature, return behavior, and ordered collections.</summary>
    /// <param name="other">The other model to compare.</param>
    /// <returns>True when the compared values are equal.</returns>
    public bool Equals(MethodModel other) => Name == other.Name && ActivityNameOverride == other.ActivityNameOverride
        && ActivityKind == other.ActivityKind && SkipTracing == other.SkipTracing && ReturnType == other.ReturnType
        && IsAsync == other.IsAsync && HasResult == other.HasResult && ReturnsVoid == other.ReturnsVoid
        && Parameters.SequenceEqual(other.Parameters) && TypeParameters.SequenceEqual(other.TypeParameters)
        && Constraints.SequenceEqual(other.Constraints);
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is MethodModel other && Equals(other);
    /// <inheritdoc/>
    public override int GetHashCode()
    {
        int hash = unchecked(Name.GetHashCode() * 397 ^ (ActivityNameOverride?.GetHashCode() ?? 0));
        hash = unchecked(hash * 397 ^ SkipTracing.GetHashCode());
        hash = unchecked(hash * 397 ^ (ActivityKind?.GetHashCode() ?? 0));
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
