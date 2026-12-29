using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Timetables;

internal readonly record struct LiveChangeId(Guid Value) : IValueObject<Guid>, IParsable<LiveChangeId>
{
    public static LiveChangeId New() => new(Guid.CreateVersion7());

    public static LiveChangeId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out LiveChangeId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new LiveChangeId(value);
        return parsed;
    }
}
