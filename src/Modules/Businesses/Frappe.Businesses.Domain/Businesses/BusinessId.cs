using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses;

internal readonly record struct BusinessId(Guid Value) : IValueObject<Guid>, IParsable<BusinessId>
{
    public static BusinessId New() => new(Guid.CreateVersion7());

    public static BusinessId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out BusinessId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new BusinessId(value);
        return parsed;
    }
}
