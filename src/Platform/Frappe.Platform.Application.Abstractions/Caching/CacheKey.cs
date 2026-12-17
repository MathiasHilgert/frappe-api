namespace Frappe.Platform.Application.Abstractions.Caching;

/// <summary>The key of one cached value. Only <see cref="CacheKeys"/> builds one, so each one names its tenant or says it is global.</summary>
public sealed record CacheKey
{
    internal CacheKey(string value, string? family)
    {
        Value = value;
        Family = family;
    }

    /// <summary>The key itself, unique across tenants, modules and languages.</summary>
    public string Value { get; }

    /// <summary>What the entries of one localized value share in every language; none for a value with no language.</summary>
    public string? Family { get; }

    public override string ToString() => Value;
}
