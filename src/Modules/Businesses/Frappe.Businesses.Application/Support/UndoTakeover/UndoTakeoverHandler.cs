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
    IOncePerRun once,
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

        if (business.PrimaryOwnerId is null)
            return BusinessErrors.Erased;

        var now = time.GetUtcNow();
        List<TakeoverUndone> undone = [];
        foreach (var takeover in takeovers.Value)
        {
            if (await UndoAsync(business, command.PersonId, takeover, now, cancellationToken) is { } one)
                undone.Add(one);
        }

        if (undone.Count == 0)
            return await once.SayAsync(Result.Failure<TakeoverUndone>(BusinessErrors.NothingToUndo), cancellationToken);

        TakeoverUndone all = new(
            undone.Select(one => one.PreviousOwnerId).FirstOrDefault(person => person is not null),
            [.. undone.SelectMany(one => one.Out)]
        );
        Tell(command.PersonId, all);
        return await once.SayAsync(Result.Of(all), cancellationToken);
    }

    /// <summary>One of the times that somebody else had the account; none when it left nothing in this business.</summary>
    private async Task<TakeoverUndone?> UndoAsync(
        Business business,
        PersonId person,
        AccountTakeover takeover,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var transfer = await businesses.FindTransferAsync(
            business.Id,
            person,
            takeover.TakenAt,
            takeover.GivenBackAt,
            cancellationToken
        );
        var undone = business.UndoTakeover(
            new(person, takeover.TakenAt, takeover.GivenBackAt, HandedOver: transfer is not null),
            now
        );
        if (undone.IsFailure)
            return null;

        transfer?.Undo(now);
        return undone.Value;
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
