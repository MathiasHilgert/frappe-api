using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Infrastructure.Codes;

internal static class Mailbox
{
    /// <summary>
    /// Where the mail ends up: <c>ana+shop@example.com</c> and <c>ana@example.com</c> are one mailbox, and would
    /// otherwise be as many as somebody cares to write.
    /// </summary>
    public static string Of(Email address)
    {
        ArgumentNullException.ThrowIfNull(address);
        var (tag, at) = (
            address.Value.IndexOf('+', StringComparison.Ordinal),
            address.Value.IndexOf('@', StringComparison.Ordinal)
        );
        return tag > 0 && tag < at ? address.Value[..tag] + address.Value[at..] : address.Value;
    }
}
