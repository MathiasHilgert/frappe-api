using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Calibrations;

/// <summary>One attempt at calibrating a widget. Every attempt has its own id, so late news of one never touches another.</summary>
internal readonly record struct CalibrationId(Guid Value) : IValueObject<Guid>, IParsable<CalibrationId>
{
    public static CalibrationId New() => new(Guid.CreateVersion7());

    public static CalibrationId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out CalibrationId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new CalibrationId(value);
        return parsed;
    }
}
