using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Support.MailTakeoverUndone;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.UndoTakeover;

/// <summary>
/// Only what happened while somebody else had the account, as Identity tells it: what its owner did before or after is
/// theirs. The last time goes first, and one that left nothing here leads to the one before.
/// </summary>
internal sealed class UndoTakeoverHandler(
    IBusinessRepository businesses,
    IIdentityFacade identity,
    IMessageSender sender,
    ICurrentPrincipal caller,
    TimeProvider time
) : ICommandHandler<UndoTakeover, Result<TakeoverUndone>>
{
    public async ValueTask<Result<TakeoverUndone>> Handle(UndoTakeover command, CancellationToken cancellationToken)
    {
        var takeovers = await identity.ListTakeoversAsync(command.PersonId.Value, cancellationToken);
        if (takeovers.IsFailure)
            return takeovers.Error;

        if (await businesses.HoldAsync(caller.Business(), cancellationToken) is not { } business)
            return BusinessErrors.NotFound;

        var now = time.GetUtcNow();
        foreach (var takeover in takeovers.Value)
        {
            var transfer = await businesses.FindTransferAsync(
                business.Id,
                command.PersonId,
                takeover.TakenAt,
                takeover.GivenBackAt,
                cancellationToken
            );
            var undone = business.UndoTakeover(
                new(command.PersonId, takeover.TakenAt, takeover.GivenBackAt, HandedOver: transfer is not null),
                now
            );
            if (undone.IsFailure)
                continue;

            transfer?.Undo(now);
            Tell(command.PersonId, undone.Value);
            return undone;
        }

        return BusinessErrors.NothingToUndo;
    }

    /// <summary>Whoever is back, whoever is out, and whoever had it and stays as an owner.</summary>
    private void Tell(PersonId owner, TakeoverUndone undone)
    {
        sender.Send(new TakeoverUndoneNotification(owner.Value, owner.Value, IsOut: false));
        foreach (var person in undone.Out)
            sender.Send(new TakeoverUndoneNotification(person.Value, owner.Value, IsOut: true));

        if (undone.PreviousOwnerId is { } previous && !undone.Out.Contains(previous))
            sender.Send(new TakeoverUndoneNotification(previous.Value, owner.Value, IsOut: false));
    }
}
