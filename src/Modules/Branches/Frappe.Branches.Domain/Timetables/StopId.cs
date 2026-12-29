using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Timetables;

internal readonly record struct StopId(Guid Value) : IValueObject<Guid>, IParsable<StopId>
{
    public static StopId New() => new(Guid.CreateVersion7());

    public static StopId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out StopId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new StopId(value);
        return parsed;
    }
}
