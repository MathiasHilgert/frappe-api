using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Invitations.ListMyInvitations;

internal sealed class ListMyInvitationsHandler(
    IListMyInvitationsQueryService invitations,
    InvitedCaller invited,
    ICurrentPrincipal caller,
    ICurrentLocale current,
    TimeProvider time
) : IQueryHandler<ListMyInvitations, Result<CursorPage<MyInvitation>>>
{
    public async ValueTask<Result<CursorPage<MyInvitation>>> Handle(
        ListMyInvitations query,
        CancellationToken cancellationToken
    )
    {
        var address = await invited.AddressAsync(caller.Person(), cancellationToken);
        if (address.IsFailure)
            return address.Error;

        var fetched = await invitations.ListAsync(
            address.Value,
            time.GetUtcNow(),
            query.Page.After is { } after ? new(after) : null,
            query.Page.Fetch,
            cancellationToken
        );
        return CursorPage.From(
            [
                .. fetched.Select(one => new MyInvitation(
                    one.Id,
                    InvitedBusiness.Of(one.BusinessId, one.Name, one.MainType, one.TypeName, one.LogoUrl, current),
                    one.ExpiresAt
                )),
            ],
            query.Page,
            one => one.Id
        );
    }
}
