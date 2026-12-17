using System.Text.RegularExpressions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Caching;

/// <summary>
/// Builds every cache key, always inside the tenant of the current work. Work that belongs to no tenant caches
/// nothing.
/// </summary>
public sealed partial class CacheKeys(ICurrentPrincipal principal, ICurrentLocale locale)
{
    /// <summary>The key of a value that reads the same in every language.</summary>
    /// <param name="name">What is cached, starting with its module: <c>widgets.label</c>.</param>
    /// <param name="parts">What tells one value from another: an id, a page, a filter.</param>
    public CacheKey For(string name, params IReadOnlyList<string> parts) =>
        new(Build(Tenant(), name, parts), family: null);

    /// <summary>
    /// The key of a value written in the language of the current work. Invalidating it drops the value in every
    /// language, not only in this one.
    /// </summary>
    /// <param name="name">What is cached, starting with its module: <c>widgets.label</c>.</param>
    /// <param name="parts">What tells one value from another: an id, a page, a filter.</param>
    public CacheKey Localized(string name, params IReadOnlyList<string> parts)
    {
        var family = Build(Tenant(), name, parts);
        return new($"{family}@{locale.Locale.Value}", family);
    }

    /// <summary>A key for platform code that is told the tenant instead of running in it.</summary>
    internal static CacheKey InTenant(TenantId tenant, string name, params IReadOnlyList<string> parts) =>
        new(Build(tenant, name, parts), family: null);

    [GeneratedRegex(
        @"^[a-z][a-z0-9-]*(\.[a-z][a-z0-9-]*)+\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Name();

    private static string Build(TenantId tenant, string name, IReadOnlyList<string> parts)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(parts);
        if (!Name().IsMatch(name))
            throw new ArgumentException(
                $"The cache name '{name}' must start with its module: 'widgets.label'.",
                nameof(name)
            );

        // Escaped, so no part can pass for the separator and reach another value's key.
        return string.Join(':', [tenant.ToString(), name, .. parts.Select(Uri.EscapeDataString)]);
    }

    private TenantId Tenant() =>
        principal.TenantId ?? throw new InvalidOperationException("Work that belongs to no tenant caches nothing.");
}
