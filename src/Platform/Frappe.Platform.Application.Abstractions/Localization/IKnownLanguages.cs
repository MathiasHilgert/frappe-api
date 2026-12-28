using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Localization;

/// <summary>The languages the platform has something to say in. Whoever lets a person choose theirs asks here first.</summary>
public interface IKnownLanguages
{
    /// <summary>
    /// Every language somebody is shown what a business writes in, those of <see cref="IsRead"/>. Whoever lets a person
    /// write translations shows them these.
    /// </summary>
    IReadOnlyCollection<Locale> Read { get; }

    /// <summary>
    /// Whether the platform speaks it, or somebody may write in it. The variant of a country it has no texts for is
    /// known too, and is served the general ones: <c>es-CO</c> reads <c>es</c>. A tag that only looks like one, such as
    /// <c>xx-nope</c>, is not.
    /// </summary>
    bool Has(Locale locale);

    /// <summary>
    /// Whether somebody is shown what a business writes in exactly this one. Nobody is in the variant of a country the
    /// platform does not name: a reader of <c>fr-CA</c> gets <c>fr</c>. Whoever keeps a translation asks here, so that a
    /// text has no more of them than there are readers for.
    /// </summary>
    bool IsRead(Locale locale);
}
