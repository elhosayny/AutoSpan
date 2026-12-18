using System;
using System.Collections.Immutable;
using System.Linq;

namespace AutoSpan;

/// <summary>Stores the values needed to generate one decorator without retaining Roslyn objects.</summary>
internal readonly struct InterfaceModel : IEquatable<InterfaceModel>
{
    /// <summary>Creates an interface model from analyzed names, support status, and members.</summary>
    /// <param name="hint">The unique generated source file name.</param>
    /// <param name="fullName">The fully qualified interface name.</param>
    /// <param name="name">The name to use or analyze.</param>
    /// <param name="className">The generated decorator class name.</param>
    /// <param name="namespaceName">The namespace containing the interface.</param>
    /// <param name="assemblyName">The name of the consumer assembly.</param>
    /// <param name="accessibility">The accessibility of the decorator.</param>
    /// <param name="supported">Whether the interface has a supported shape.</param>
    /// <param name="methods">The interface methods in declaration order.</param>
    /// <param name="properties">The forwarded property names, qualified types and getter flow contracts.</param>
    public InterfaceModel(string hint, string fullName, string name, string className, string namespaceName,
        string assemblyName, string accessibility, bool supported, ImmutableArray<MethodModel> methods,
        ImmutableArray<(string Name, string Type, string? PropertyFlow, string? ReturnFlow)> properties)
    {
        Hint = hint;
        FullName = fullName;
        Name = name;
        ClassName = className;
        NamespaceName = namespaceName;
        AssemblyName = assemblyName;
        Accessibility = accessibility;
        Supported = supported;
        Methods = methods;
        Properties = properties;
    }

    public string Hint { get; }
    public string FullName { get; }
    public string Name { get; }
    public string ClassName { get; }
    public string NamespaceName { get; }
    public string AssemblyName { get; }
    public string Accessibility { get; }
    public bool Supported { get; }
    public ImmutableArray<MethodModel> Methods { get; }
    public ImmutableArray<(string Name, string Type, string? PropertyFlow, string? ReturnFlow)> Properties { get; }
    public string ServiceType => Supported ? FullName : "";
    public string DecoratorType => "global::" + (NamespaceName.Length == 0 ? "" : NamespaceName + ".") + "@" + ClassName;

    /// <summary>Compares all model values, including the member sequences.</summary>
    /// <param name="other">The other model to compare.</param>
    /// <returns>True when the compared values are equal.</returns>
    public bool Equals(InterfaceModel other) => Hint == other.Hint && FullName == other.FullName && Name == other.Name
        && ClassName == other.ClassName && NamespaceName == other.NamespaceName && AssemblyName == other.AssemblyName
        && Accessibility == other.Accessibility && Supported == other.Supported
        && Methods.SequenceEqual(other.Methods) && Properties.SequenceEqual(other.Properties);
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is InterfaceModel other && Equals(other);
    /// <inheritdoc/>
    public override int GetHashCode()
    {
        int hash = Hint.GetHashCode();
        foreach (var method in Methods)
        {
            hash = unchecked(hash * 397 ^ method.GetHashCode());
        }

        foreach (var property in Properties)
        {
            hash = unchecked(hash * 397 ^ property.GetHashCode());
        }

        return hash;
    }
}
