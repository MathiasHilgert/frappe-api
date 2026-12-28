using Frappe.Businesses.Application.Ports;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.CutShortWhatWaits;

/// <summary>
/// The invitations and the offer of every business that person commands are good for nothing from now on. Each business says
/// so by itself when it settles. Its owner invites again whoever they want.
/// </summary>
internal sealed class CutShortWhatWaitsHandler(IBusinessRepository businesses, TimeProvider time)
    : ICommandHandler<CutShortWhatWaits, Result>
{
    public async ValueTask<Result> Handle(CutShortWhatWaits command, CancellationToken cancellationToken)
    {
        foreach (var id in await businesses.ListOfAsync(command.PersonId, cancellationToken))
        {
            var business = await businesses.HoldAsync(id, cancellationToken);
            if (business?.PrimaryOwnerId == command.PersonId)
                business.CutShort(command.GivenBackAt, time.GetUtcNow());
        }

        return Result.Success;
    }
}
