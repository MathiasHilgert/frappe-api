using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Timetables;

internal readonly record struct PeriodId(Guid Value) : IValueObject<Guid>, IParsable<PeriodId>
{
    public static PeriodId New() => new(Guid.CreateVersion7());

    public static PeriodId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out PeriodId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new PeriodId(value);
        return parsed;
    }
}
