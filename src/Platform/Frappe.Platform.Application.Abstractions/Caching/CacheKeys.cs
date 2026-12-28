using System.Text.RegularExpressions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Caching;

/// <summary>
/// Builds every cache key, inside the tenant of the current work unless the key says it is global. Work that belongs
/// to no tenant caches only global values.
/// </summary>
public sealed partial class CacheKeys(ICurrentPrincipal principal, ICurrentLocale locale)
{
    /// <summary>Owns the global keys. A tenant is a UUID, so none can be called this.</summary>
    private const string EveryTenant = "global";

    /// <summary>
    /// The key of a value of one tenant, for what the platform asks outside of its work: which language it speaks, what is
    /// turned on for it. A use case never names a tenant: it takes <see cref="For"/>, inside of its own.
    /// </summary>
    /// <param name="tenant">Whose value it is.</param>
    /// <param name="name">What is cached, starting with its module: <c>businesses.language</c>.</param>
    /// <param name="parts">What tells one value from another: an id, a page, a filter.</param>
    public static CacheKey InTenant(TenantId tenant, string name, params IReadOnlyList<string> parts) =>
        new(Build(tenant.ToString(), name, parts), family: null, isGlobal: false);

    /// <summary>The key of a value that reads the same in every language.</summary>
    /// <param name="name">What is cached, starting with its module: <c>widgets.label</c>.</param>
    /// <param name="parts">What tells one value from another: an id, a page, a filter.</param>
    public CacheKey For(string name, params IReadOnlyList<string> parts) =>
        new(Build(Tenant(), name, parts), family: null, isGlobal: false);

    /// <summary>
    /// The key of a value written in the language of the current work. Invalidating it drops the value in every
    /// language, not only in this one.
    /// </summary>
    /// <param name="name">What is cached, starting with its module: <c>widgets.label</c>.</param>
    /// <param name="parts">What tells one value from another: an id, a page, a filter.</param>
    public CacheKey Localized(string name, params IReadOnlyList<string> parts)
    {
        var family = Build(Tenant(), name, parts);
        return new($"{family}@{locale.Locale.Value}", family, isGlobal: false);
    }

    /// <summary>
    /// The key of a value that holds what a business wrote, in the language of whoever reads it now. Invalidating it drops
    /// the value in every language, not only in this one.
    /// </summary>
    /// <param name="name">What is cached, starting with its module: <c>widgets.label</c>.</param>
    /// <param name="parts">What tells one value from another: an id, a page, a filter.</param>
    public CacheKey ForReader(string name, params IReadOnlyList<string> parts)
    {
        var family = Build(Tenant(), name, parts);
        return new($"{family}@{locale.Reader.Value}", family, isGlobal: false);
    }

    /// <summary>
    /// The key of a value that is the same for every tenant. Only what comes from tables every business reads goes here:
    /// whatever is cached under it is served to every tenant, so never what comes from a private one. So only work that belongs to no tenant creates the value; the
    /// work of a tenant that changed what it copies drops it.
    /// </summary>
    /// <param name="name">What is cached, starting with its module: <c>widgets.materials</c>.</param>
    /// <param name="parts">What tells one value from another: an id, a page, a filter.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Callers build every key through the injected instance."
    )]
    public CacheKey Global(string name, params IReadOnlyList<string> parts) =>
        new(Build(EveryTenant, name, parts), family: null, isGlobal: true);

    /// <summary>
    /// The key of a value that is the same for every tenant, written in the language of the current work.
    /// Invalidating it drops the value in every language.
    /// </summary>
    /// <param name="name">What is cached, starting with its module: <c>widgets.materials</c>.</param>
    /// <param name="parts">What tells one value from another: an id, a page, a filter.</param>
    public CacheKey GlobalLocalized(string name, params IReadOnlyList<string> parts)
    {
        var family = Build(EveryTenant, name, parts);
        return new($"{family}@{locale.Locale.Value}", family, isGlobal: true);
    }

    internal static void RequireName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!Name().IsMatch(name))
            throw new ArgumentException(
                $"The cache name '{name}' must start with its module: 'widgets.label'.",
                nameof(name)
            );
    }

    [GeneratedRegex(
        @"^[a-z][a-z0-9-]*(\.[a-z][a-z0-9-]*)+\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Name();

    private static string Build(string owner, string name, IReadOnlyList<string> parts)
    {
        RequireName(name);
        ArgumentNullException.ThrowIfNull(parts);

        // Escaped, so no part can pass for the separator and reach another value's key.
        return string.Join(':', [owner, name, .. parts.Select(Uri.EscapeDataString)]);
    }

    private string Tenant() =>
        principal.TenantId?.ToString()
        ?? throw new InvalidOperationException("Work that belongs to no tenant caches only what every business reads.");
}
