using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Businesses.Application.Invitations;

internal static class InvitationMails
{
    /// <summary>
    /// Counts a mail once, however many times the platform runs the work again: the count is not in the database.
    /// </summary>
    public static ValueTask<TimeSpan?> TakeAsync(
        this IOncePerRun once,
        IInvitationAllowance allowance,
        PersonId by,
        InvitedEmail email,
        CancellationToken cancellationToken
    ) =>
        once.RunAsync(
            nameof(IInvitationAllowance),
            async token => await allowance.TakeAsync(by, email, token),
            cancellationToken
        );
}
