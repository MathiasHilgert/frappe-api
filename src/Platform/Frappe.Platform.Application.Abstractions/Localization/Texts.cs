using System.Globalization;
using System.Resources;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Application.Abstractions.Localization;

/// <summary>
/// The texts of the system in one language, from the <c>.resx</c> files next to what says them. The build makes a class
/// of each one, so a name that does not exist does not compile:
/// <c>Texts.Of(ReadyTexts.ResourceManager, locale).Get(nameof(ReadyTexts.Title))</c>.
/// </summary>
public sealed class Texts
{
    /// <summary>The language of the files that name none.</summary>
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    private readonly ResourceManager _resources;
    private readonly CultureInfo _culture;

    private Texts(ResourceManager resources, CultureInfo culture) => (_resources, _culture) = (resources, culture);

    /// <summary>
    /// The language they are in, which is what an answer or a mail says of itself: English when nobody wrote the one that
    /// was asked for.
    /// </summary>
    public Locale Locale => Locale.Create(_culture.Name).Value;

    public static Texts Of(ResourceManager resources, Locale locale)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(locale);
        var culture = CultureInfo.GetCultureInfo(locale.Value);
        return new(resources, IsWritten(resources, culture) ? culture : English);
    }

    /// <summary>
    /// The text in that language, with its <c>{0}</c> filled in: one that is left without its value throws. What the
    /// language lacks comes from the more general one, <c>es</c> for <c>es-MX</c>, and at last from English.
    /// </summary>
    public string Get(string name, params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var text = _resources.GetString(name, _culture)
            ?? throw new KeyNotFoundException($"There is no text '{name}' in {_resources.BaseName}.");
        return string.Format(_culture, text, values);
    }

    /// <summary>
    /// Whether there is a file in that language or in the more general one. Without it the words would be English and the
    /// dates and the numbers among them of another language.
    /// </summary>
    private static bool IsWritten(ResourceManager resources, CultureInfo culture) =>
        string.Equals(culture.TwoLetterISOLanguageName, English.Name, StringComparison.Ordinal)
        || !ReferenceEquals(
            resources.GetResourceSet(culture, createIfNotExists: true, tryParents: true),
            resources.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true)
        );
}
