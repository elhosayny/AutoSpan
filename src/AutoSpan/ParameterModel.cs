using System;

namespace AutoSpan;

internal readonly struct ParameterModel : IEquatable<ParameterModel>
{
    /// <summary>Creates a value model for a parameter, its tag, and declaration metadata.</summary>
    /// <param name="name">The name to use or analyze.</param>
    /// <param name="type">The parameter or symbol type to inspect.</param>
    /// <param name="tagName">The opted-in tag name, or null when no tag is recorded.</param>
    /// <param name="isParams">Whether the parameter is a params array.</param>
    /// <param name="defaultValue">The formatted default expression, if any.</param>
    /// <param name="dateTimeDefaultTicks">The DateTime default in ticks, if applicable.</param>
    /// <param name="defaultValueAttribute">The formatted default-value attributes, if needed.</param>
    /// <param name="callerInfoAttribute">The formatted caller information attribute, if present.</param>
    /// <param name="optionalWithoutDefault">Whether the parameter is optional without an explicit default.</param>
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
    /// <summary>Compares the values that determine the generated parameter declaration and tag.</summary>
    /// <param name="other">The other model to compare.</param>
    /// <returns>True when the compared values are equal.</returns>
    public bool Equals(ParameterModel other) => Name == other.Name && Type == other.Type && TagName == other.TagName
        && IsParams == other.IsParams && DefaultValue == other.DefaultValue && DateTimeDefaultTicks == other.DateTimeDefaultTicks
        && DefaultValueAttribute == other.DefaultValueAttribute && CallerInfoAttribute == other.CallerInfoAttribute
        && OptionalWithoutDefault == other.OptionalWithoutDefault;
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ParameterModel other && Equals(other);
    /// <inheritdoc/>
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
