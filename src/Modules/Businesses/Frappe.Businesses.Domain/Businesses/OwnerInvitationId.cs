using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses;

internal readonly record struct OwnerInvitationId(Guid Value) : IValueObject<Guid>, IParsable<OwnerInvitationId>
{
    public static OwnerInvitationId New() => new(Guid.CreateVersion7());

    public static OwnerInvitationId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out OwnerInvitationId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new OwnerInvitationId(value);
        return parsed;
    }
}
