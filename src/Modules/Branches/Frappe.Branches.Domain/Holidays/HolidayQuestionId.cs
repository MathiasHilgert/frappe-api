using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Holidays;

internal readonly record struct HolidayQuestionId(Guid Value) : IValueObject<Guid>, IParsable<HolidayQuestionId>
{
    public static HolidayQuestionId New() => new(Guid.CreateVersion7());

    public static HolidayQuestionId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out HolidayQuestionId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new HolidayQuestionId(value);
        return parsed;
    }
}
