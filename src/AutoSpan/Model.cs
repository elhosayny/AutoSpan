using System;

namespace AutoSpan;

internal readonly struct Model : IEquatable<Model>
{
    public Model(string hint, string source, string serviceType, string decoratorType)
    {
        Hint = hint;
        Source = source;
        ServiceType = serviceType;
        DecoratorType = decoratorType;
    }

    public string Hint { get; }
    public string Source { get; }
    public string ServiceType { get; }
    public string DecoratorType { get; }

    public bool Equals(Model other) => Hint == other.Hint && Source == other.Source && ServiceType == other.ServiceType && DecoratorType == other.DecoratorType;

    public override bool Equals(object? obj) => obj is Model other && Equals(other);

    public override int GetHashCode() => unchecked((Hint.GetHashCode() * 397) ^ Source.GetHashCode());
}

