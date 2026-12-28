using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Businesses.Infrastructure.Invitations;

/// <summary>
/// One a minute and five a day, counted once for every replica. When the store of the counts does not answer the
/// invitation is sent: the limit of each caller still holds.
/// </summary>
internal sealed class InvitationAllowance(ISharedWindows windows, IPersonalLookup lookup) : IInvitationAllowance
{
    private static readonly SharedWindow[] Windows =
    [
        // A window that slides may last a little more than it says. With two seconds less, whoever comes back when they
        // were told is never too soon.
        new(Limit: 1, TimeSpan.FromSeconds(58), Slides: true),
        new(Limit: 5, TimeSpan.FromDays(1), Slides: true),
    ];

    public async Task<TimeSpan?> TakeAsync(PersonId by, InvitedEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);

        // The store is not where personal data is kept: it gets a hash that only the platform can make.
        var address = Convert.ToHexString(lookup.HashInNoTenant(MailboxOf(email.Value)));
        var answer = await windows.TakeAsync(
            $"businesses:invitations:{by.Value:N}:{address}",
            Windows,
            cancellationToken
        );
        return answer is { IsTaken: false } refused ? refused.RetryAfter : null;
    }

    /// <summary>
    /// Where the mail ends up: <c>ana+shop@example.com</c> and <c>ana@example.com</c> are one mailbox, and would otherwise
    /// be as many as somebody cares to write.
    /// </summary>
    private static string MailboxOf(string address)
    {
        var (tag, at) = (
            address.IndexOf('+', StringComparison.Ordinal),
            address.IndexOf('@', StringComparison.Ordinal)
        );
        return tag > 0 && tag < at ? address[..tag] + address[at..] : address;
    }
}
