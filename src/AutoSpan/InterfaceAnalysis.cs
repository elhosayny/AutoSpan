using System;
using System.Collections.Immutable;
using System.Linq;

namespace AutoSpan;

/// <summary>Keeps validation results separate from the model that drives source emission.</summary>
internal readonly struct InterfaceAnalysis : IEquatable<InterfaceAnalysis>
{
    public InterfaceAnalysis(InterfaceModel model, ImmutableArray<GeneratorDiagnostic> diagnostics)
    {
        Model = model;
        Diagnostics = diagnostics;
    }

    public InterfaceModel Model { get; }
    public ImmutableArray<GeneratorDiagnostic> Diagnostics { get; }

    public bool Equals(InterfaceAnalysis other) => Model.Equals(other.Model) && Diagnostics.SequenceEqual(other.Diagnostics);
    public override bool Equals(object? obj) => obj is InterfaceAnalysis other && Equals(other);
    public override int GetHashCode() => unchecked(Model.GetHashCode() * 397 ^ Diagnostics.Length);
}
