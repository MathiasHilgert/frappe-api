using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Businesses;

/// <summary>
/// The language a business writes in: which one it begins with, and the copy of it that every request without one reads.
/// </summary>
internal sealed class BusinessLanguage(
    IKnownLanguages languages,
    ICurrentLocale current,
    INewTenantLocale spoken,
    ICache cache,
    CacheKeys keys
)
{
    /// <summary>What it is cached as. Whoever changes the language drops the copy.</summary>
    public const string Name = "businesses.language";

    /// <summary>Drops the copy, so the next request reads the one it has.</summary>
    public ValueTask ForgetAsync(CancellationToken cancellationToken) =>
        cache.InvalidateAsync(keys.For(Name), cancellationToken);

    /// <summary>
    /// The one a new business begins with: the one that was said, or else the one of whoever creates it. The answer is
    /// in it from now on, unless nobody knows it or the caller asked for another.
    /// </summary>
    public Locale Begin(Locale? said)
    {
        var language = said ?? current.Reader;
        if (languages.Has(language))
            spoken.Settle(language);

        return language;
    }

    /// <summary>
    /// The one a business that was just created has. Whoever repeats its request at once may have been told that it had
    /// none yet.
    /// </summary>
    public void GoOn(Locale kept) => spoken.Settle(kept);
}
