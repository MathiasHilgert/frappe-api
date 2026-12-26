using Frappe.Platform.Triggers.Internal;

namespace Frappe.Platform.Triggers;

/// <summary>The languages the platform speaks.</summary>
public sealed class LocalizationOptions
{
    public const string Section = "Localization";

    /// <summary>The locale of a caller that asked for none, in a tenant that has none.</summary>
    [LocaleTags]
    public string Default { get; set; } = "en";

    /// <summary>
    /// The locales a request may be answered in, besides the default. <c>Accept-Language</c> chooses among them and
    /// never outside: the locale is part of cache keys, so a caller must not be able to invent one.
    /// </summary>
    [LocaleTags]
    public IList<string> Supported { get; } = [];

    /// <summary>
    /// The locales what a business writes may be read in: those of the catalogue of languages. <c>Accept-Language</c>
    /// chooses among them too, and never outside. The system says nothing in most of them.
    /// </summary>
    [LocaleTags]
    public IList<string> Content { get; } = [];
}
