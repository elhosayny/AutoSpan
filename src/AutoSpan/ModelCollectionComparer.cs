using System.Collections.Generic;
using System.Collections.Immutable;

namespace AutoSpan;

internal sealed class ModelCollectionComparer : IEqualityComparer<ImmutableArray<Model>>
{
    public static ModelCollectionComparer Instance { get; } = new ModelCollectionComparer();

    public bool Equals(ImmutableArray<Model> x, ImmutableArray<Model> y)
    {
        if (x.Length != y.Length) return false;
        for (int i = 0; i < x.Length; i++)
        {
            if (!x[i].Equals(y[i])) return false;
        }

        return true;
    }

    public int GetHashCode(ImmutableArray<Model> models)
    {
        int hash = 17;
        foreach (var model in models) hash = unchecked(hash * 31 + model.GetHashCode());
        return hash;
    }
}
