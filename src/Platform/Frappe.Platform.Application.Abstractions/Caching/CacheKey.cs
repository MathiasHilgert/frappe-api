namespace Frappe.Platform.Application.Abstractions.Caching;

/// <summary>The key of one cached value. Only <see cref="CacheKeys"/> builds one, so each one names its tenant or says it is global.</summary>
public sealed record CacheKey
{
    internal CacheKey(string value, string? family, bool isGlobal)
    {
        Value = value;
        Family = family;
        IsGlobal = isGlobal;
    }

    /// <summary>The key itself, unique across tenants, modules and languages.</summary>
    public string Value { get; }

    /// <summary>What the entries of one localized value share in every language; none for a value with no language.</summary>
    public string? Family { get; }

    /// <summary>
    /// Whether every tenant is served the value. The work of a tenant drops such a value and never creates it:
    /// what it reads may be that tenant's.
    /// </summary>
    public bool IsGlobal { get; }

    public override string ToString() => Value;
}
