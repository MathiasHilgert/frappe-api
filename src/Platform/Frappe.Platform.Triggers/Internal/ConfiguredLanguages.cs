using System.Collections.Frozen;
using System.Globalization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>
/// The languages of <see cref="LocalizationOptions"/>. The languages the runtime knows are not asked: they change with
/// the machine, and real ones, such as Guaraní, are not among them.
/// </summary>
internal sealed class ConfiguredLanguages(IOptions<LocalizationOptions> options) : IKnownLanguages
{
    private readonly FrozenSet<Locale> _known = options
        .Value.Supported.Concat(options.Value.Content)
        .Append(options.Value.Default)
        .Select(tag => Locale.Create(tag).Value)
        .ToFrozenSet();

    private readonly FrozenSet<Locale> _read = options
        .Value.Content.Select(tag => Locale.Create(tag).Value)
        .ToFrozenSet();

    public IReadOnlyCollection<Locale> Read => _read;

    public bool IsRead(Locale locale) => _read.Contains(locale);

    public bool Has(Locale locale)
    {
        ArgumentNullException.ThrowIfNull(locale);
        return _known.Contains(locale)
            || (locale.Value.Split('-') is [_, var place] && _known.Contains(locale.Parent!) && IsPlace(place));
    }

    /// <summary>Whether it is the code of a country, or of a part of the world: <c>AR</c>, <c>419</c>.</summary>
    private static bool IsPlace(string code)
    {
        if (code.Length != 2 && !(code.Length == 3 && code.All(char.IsAsciiDigit)))
            return false;

        try
        {
            _ = new RegionInfo(code);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
