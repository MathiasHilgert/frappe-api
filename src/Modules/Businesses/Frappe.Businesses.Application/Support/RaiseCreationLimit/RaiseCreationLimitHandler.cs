using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.RaiseCreationLimit;

internal sealed class RaiseCreationLimitHandler(ICreationRepository creations, IIdentityFacade identity)
    : ICommandHandler<RaiseCreationLimit, Result>
{
    public async ValueTask<Result> Handle(RaiseCreationLimit command, CancellationToken cancellationToken)
    {
        // An id copied by halves, or the one of a business, would be raised and nobody would notice.
        var people = await identity.ListPeopleAsync([command.PersonId.Value], cancellationToken);
        if (people.IsFailure)
            return people.Error;

        if (people.Value.Count == 0)
            return BusinessErrors.NoSuchPerson;

        var limit = await creations.HoldLimitAsync(command.PersonId, cancellationToken);
        limit.RaiseTo(command.Limit);
        return Result.Success;
    }
}
