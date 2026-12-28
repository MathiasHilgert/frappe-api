using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses;

internal readonly record struct OwnershipTransferOfferId(Guid Value)
    : IValueObject<Guid>,
        IParsable<OwnershipTransferOfferId>
{
    public static OwnershipTransferOfferId New() => new(Guid.CreateVersion7());

    public static OwnershipTransferOfferId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse(
        [NotNullWhen(true)] string? s,
        IFormatProvider? provider,
        out OwnershipTransferOfferId result
    )
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new OwnershipTransferOfferId(value);
        return parsed;
    }
}
