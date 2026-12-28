using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.ListBusinesses;

internal sealed class ListBusinessesHandler(
    IListBusinessesQueryService businesses,
    ICurrentPrincipal caller,
    ICurrentLocale current
) : IQueryHandler<ListBusinesses, Result<CursorPage<BusinessSummary>>>
{
    private static Error CursorIsGone =>
        Error.Validation([
            new FieldError("cursor", PagingErrors.InvalidCursorCode, "cursor is not one this API returned."),
        ]);

    public async ValueTask<Result<CursorPage<BusinessSummary>>> Handle(
        ListBusinesses query,
        CancellationToken cancellationToken
    )
    {
        var fetched = await businesses.ListAsync(
            caller.Person(),
            query.Page.After is { } after ? new(after) : null,
            query.Page.Fetch,
            cancellationToken
        );

        // A page that says there is another is followed by one with something in it, unless its last business went away
        // in between: whoever reads starts again, and does not take what they have for all there is.
        if (fetched.Count == 0 && query.Page.After is not null)
            return CursorIsGone;

        return CursorPage.From([.. fetched.Select(Summary)], query.Page, one => one.Id);
    }

    private BusinessSummary Summary(OwnedBusiness business) =>
        new(
            business.Id.Value,
            business.Name,
            new(business.MainType, business.TypeName.For(current.Reader, current.Locale)),
            business.Life.State is BusinessState.Open ? business.LogoUrl : null,
            business.Life.State,
            business.Life.ClosesOn,
            business.Role
        );
}
