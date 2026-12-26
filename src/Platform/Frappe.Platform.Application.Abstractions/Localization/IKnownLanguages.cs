using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Localization;

/// <summary>The languages the platform has something to say in. Whoever lets a person choose theirs asks here first.</summary>
public interface IKnownLanguages
{
    /// <summary>
    /// Whether the platform speaks it, or somebody may write in it. The variant of a country it has no texts for is
    /// known too, and is served the general ones: <c>es-CO</c> reads <c>es</c>. A tag that only looks like one, such as
    /// <c>xx-nope</c>, is not.
    /// </summary>
    bool Has(Locale locale);
}
