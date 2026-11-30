using System;

namespace AutoSpan;

internal readonly struct ParameterModel : IEquatable<ParameterModel>
{
    public ParameterModel(string name, string type, string? tagName)
    {
        Name = name;
        Type = type;
        TagName = tagName;
    }

    public string Name { get; }
    public string Type { get; }
    public string? TagName { get; }
    public bool Equals(ParameterModel other) => Name == other.Name && Type == other.Type && TagName == other.TagName;
    public override bool Equals(object? obj) => obj is ParameterModel other && Equals(other);
    public override int GetHashCode() => unchecked((Name.GetHashCode() * 397) ^ Type.GetHashCode());
}
