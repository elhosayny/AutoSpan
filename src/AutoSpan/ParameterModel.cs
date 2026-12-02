using System;

namespace AutoSpan;

internal readonly struct ParameterModel : IEquatable<ParameterModel>
{
    public ParameterModel(string name, string type, string? tagName, bool isParams = false, string? defaultValue = null, long? dateTimeDefaultTicks = null, string? defaultValueAttribute = null, string? callerInfoAttribute = null, bool optionalWithoutDefault = false)
    {
        Name = name;
        Type = type;
        TagName = tagName;
        IsParams = isParams;
        DefaultValue = defaultValue;
        DateTimeDefaultTicks = dateTimeDefaultTicks;
        DefaultValueAttribute = defaultValueAttribute;
        CallerInfoAttribute = callerInfoAttribute;
        OptionalWithoutDefault = optionalWithoutDefault;
    }

    public string Name { get; }
    public string Type { get; }
    public string? TagName { get; }
    public bool IsParams { get; }
    public string? DefaultValue { get; }
    public long? DateTimeDefaultTicks { get; }
    public string? DefaultValueAttribute { get; }
    public string? CallerInfoAttribute { get; }
    public bool OptionalWithoutDefault { get; }
    public bool Equals(ParameterModel other) => Name == other.Name && Type == other.Type && TagName == other.TagName
        && IsParams == other.IsParams && DefaultValue == other.DefaultValue && DateTimeDefaultTicks == other.DateTimeDefaultTicks
        && DefaultValueAttribute == other.DefaultValueAttribute && CallerInfoAttribute == other.CallerInfoAttribute
        && OptionalWithoutDefault == other.OptionalWithoutDefault;
    public override bool Equals(object? obj) => obj is ParameterModel other && Equals(other);
    public override int GetHashCode()
    {
        int hash = Name.GetHashCode();
        hash = unchecked(hash * 397 ^ Type.GetHashCode());
        hash = unchecked(hash * 397 ^ (TagName?.GetHashCode() ?? 0));
        hash = unchecked(hash * 397 ^ IsParams.GetHashCode());
        hash = unchecked(hash * 397 ^ (DefaultValue?.GetHashCode() ?? 0));
        hash = unchecked(hash * 397 ^ DateTimeDefaultTicks.GetHashCode());
        hash = unchecked(hash * 397 ^ (DefaultValueAttribute?.GetHashCode() ?? 0));
        hash = unchecked(hash * 397 ^ (CallerInfoAttribute?.GetHashCode() ?? 0));
        return unchecked(hash * 397 ^ OptionalWithoutDefault.GetHashCode());
    }
}
