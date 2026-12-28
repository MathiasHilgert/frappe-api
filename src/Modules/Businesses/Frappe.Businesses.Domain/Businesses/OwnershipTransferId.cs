using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses;

internal readonly record struct OwnershipTransferId(Guid Value) : IValueObject<Guid>, IParsable<OwnershipTransferId>
{
    public static OwnershipTransferId New() => new(Guid.CreateVersion7());

    public static OwnershipTransferId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse(
        [NotNullWhen(true)] string? s,
        IFormatProvider? provider,
        out OwnershipTransferId result
    )
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new OwnershipTransferId(value);
        return parsed;
    }
}
