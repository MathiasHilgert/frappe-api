using Frappe.Businesses.Contracts;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.GetBusinessFacts;

internal sealed class GetBusinessFactsHandler(
    IGetBusinessFactsQueryService businesses,
    ICurrentPrincipal caller,
    ICurrentLocale current
) : IQueryHandler<GetBusinessFacts, Result<BusinessFacts>>
{
    public async ValueTask<Result<BusinessFacts>> Handle(GetBusinessFacts query, CancellationToken cancellationToken)
    {
        if (await businesses.FindAsync(caller.Business(), cancellationToken) is not var (life, profile))
            return BusinessErrors.NotFound;

        var description = ReadText.Of(profile.Description, current);
        return new BusinessFacts(
            life.State is BusinessState.Open,
            profile.Name.Value,
            profile.Language.Value,
            [profile.MainType.Value, .. profile.OtherTypes.Select(type => type.Value)],
            description is null ? null : new(description.Text, description.Language),
            new(
                profile.Phone?.Value,
                profile.Whatsapp?.Value,
                profile.Email?.Value,
                profile.Website?.Value,
                profile.Instagram?.Value,
                profile.Facebook?.Value,
                profile.Tiktok?.Value,
                profile.X?.Value
            )
        );
    }
}
