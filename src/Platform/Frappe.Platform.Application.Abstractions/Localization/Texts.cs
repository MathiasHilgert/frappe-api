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
    private readonly ResourceManager _resources;
    private readonly CultureInfo _culture;

    private Texts(ResourceManager resources, CultureInfo culture) => (_resources, _culture) = (resources, culture);

    public static Texts Of(ResourceManager resources, Locale locale)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(locale);
        return new(resources, CultureInfo.GetCultureInfo(locale.Value));
    }

    /// <summary>
    /// The text in that language, with its <c>{0}</c> filled in when it has any. What the language lacks comes from the
    /// more general one, <c>es</c> for <c>es-MX</c>, and at last from English.
    /// </summary>
    public string Get(string name, params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var text = _resources.GetString(name, _culture)
            ?? throw new KeyNotFoundException($"There is no text '{name}' in {_resources.BaseName}.");
        return values.Length == 0 ? text : string.Format(_culture, text, values);
    }
}
