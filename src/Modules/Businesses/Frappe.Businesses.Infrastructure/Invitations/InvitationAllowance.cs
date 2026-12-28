using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence;

namespace Frappe.Businesses.Infrastructure.Invitations;

/// <summary>
/// One a minute and five a day to each address, and a hundred a day in all, counted once for every replica. When the store of the counts does not answer the
/// invitation is sent: the limit of each caller still holds.
/// </summary>
internal sealed class InvitationAllowance(ISharedWindows windows, IPersonalLookup lookup) : IInvitationAllowance
{
    private static readonly SharedWindow[] ToOneAddress =
    [
        // A window that slides may last a little more than it says. With two seconds less, whoever comes back when they
        // were told is never too soon.
        new(Limit: 1, TimeSpan.FromSeconds(58), Slides: true),
        new(Limit: 5, TimeSpan.FromDays(1), Slides: true),
    ];

    /// <summary>More than the owners of many businesses, and far less than whoever writes to strangers would want.</summary>
    private static readonly SharedWindow[] InAll = [new(Limit: 100, TimeSpan.FromDays(1), Slides: true)];

    public async Task<TimeSpan?> TakeAsync(PersonId by, InvitedEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);

        // The store is not where personal data is kept: it gets a hash that only the platform can make.
        var address = Convert.ToHexString(lookup.HashInNoTenant(Mailbox.Of(email.Value)));
        var person = $"businesses:invitations:{by.Value:N}";
        return await TakeAsync($"{person}:{address}", ToOneAddress, cancellationToken)
            ?? await TakeAsync(person, InAll, cancellationToken);
    }

    private async Task<TimeSpan?> TakeAsync(string name, SharedWindow[] allowed, CancellationToken cancellationToken) =>
        await windows.TakeAsync(name, allowed, cancellationToken) is { IsTaken: false } refused
            ? refused.RetryAfter
            : null;
}
