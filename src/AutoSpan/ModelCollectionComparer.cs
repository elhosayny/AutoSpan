using System.Collections.Generic;
using System.Collections.Immutable;

namespace AutoSpan;

/// <summary>Compares collected interface models by sequence so unchanged inputs can be reused.</summary>
internal sealed class ModelCollectionComparer : IEqualityComparer<ImmutableArray<InterfaceModel>>
{
    public static ModelCollectionComparer Instance { get; } = new ModelCollectionComparer();

    /// <summary>Compares interface models in sequence order.</summary>
    /// <param name="x">The first sequence of interface models.</param>
    /// <param name="y">The second sequence of interface models.</param>
    /// <returns>True when the compared values are equal.</returns>
    public bool Equals(ImmutableArray<InterfaceModel> x, ImmutableArray<InterfaceModel> y)
    {
        if (x.Length != y.Length)
        {
            return false;
        }

        for (int i = 0; i < x.Length; i++)
        {
            if (!x[i].Equals(y[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Computes a sequence-sensitive hash for the collected models.</summary>
    /// <param name="models">The collected interface models.</param>
    /// <returns>A hash code for the model or model sequence.</returns>
    public int GetHashCode(ImmutableArray<InterfaceModel> models)
    {
        int hash = 17;
        foreach (var model in models)
        {
            hash = unchecked(hash * 31 + model.GetHashCode());
        }

        return hash;
    }
}
