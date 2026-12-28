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

        if (business.PrimaryOwnerId is not { } primary)
            return BusinessErrors.Erased;

        var now = time.GetUtcNow();
        var transfers = await businesses.ListTransfersAsync(business.Id, cancellationToken);
        List<TakeoverUndone> undone = [];
        foreach (var takeover in takeovers.Value)
        {
            StolenAccount stolen = new(command.PersonId, takeover.TakenAt, takeover.GivenBackAt, primary, transfers);
            if (Undo(business, stolen, now) is { } one)
                undone.Add(one);
        }

        if (undone.Count == 0)
            return await once.SayAsync(Result.Failure<TakeoverUndone>(BusinessErrors.NothingToUndo), cancellationToken);

        TakeoverUndone all = new(
            undone.Select(one => one.PreviousOwnerId).FirstOrDefault(person => person is not null),
            [.. undone.SelectMany(one => one.Out)]
        );
        Tell(command.PersonId, business, all);
        return await once.SayAsync(Result.Of(all), cancellationToken);
    }

    /// <summary>One of the times that somebody else had the account; none when it left nothing in this business.</summary>
    private static TakeoverUndone? Undo(Business business, StolenAccount stolen, DateTimeOffset now)
    {
        var undone = business.UndoTakeover(stolen, now);
        if (undone.IsFailure)
            return null;

        stolen.HandedOver?.Undo(now);
        return undone.Value;
    }

    /// <summary>
    /// Whose account it was, whoever is out, whoever had it and stays as an owner, and whoever has it by right. What each one
    /// reads depends on whose the business is. Somebody who is not in it any more, and was not put out now, hears nothing.
    /// </summary>
    private void Tell(PersonId owner, Business business, TakeoverUndone undone)
    {
        if (business.Owners.Any(one => one.PersonId == owner))
            sender.Send(new TakeoverUndoneNotification(owner.Value, owner.Value, TakeoverReader.Owner));

        if (business.PrimaryOwnerId is { } primary && primary != owner)
            sender.Send(new TakeoverUndoneNotification(primary.Value, owner.Value, TakeoverReader.Primary));

        foreach (var person in undone.Out)
            sender.Send(new TakeoverUndoneNotification(person.Value, owner.Value, TakeoverReader.Out));

        if (undone.PreviousOwnerId is { } previous && !undone.Out.Contains(previous))
            sender.Send(new TakeoverUndoneNotification(previous.Value, owner.Value, TakeoverReader.Previous));
    }
}
