using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.GetProfileText;

internal sealed class GetProfileTextHandler(
    IGetProfileTextQueryService texts,
    IKnownLanguages languages,
    ICurrentPrincipal caller
) : IQueryHandler<GetProfileText, Result<ProfileTextResponse>>
{
    public async ValueTask<Result<ProfileTextResponse>> Handle(
        GetProfileText query,
        CancellationToken cancellationToken
    )
    {
        var stored = await texts.FindAsync(caller.Business(), query.Text, cancellationToken);
        if (stored is null)
            return BusinessErrors.NotFound;

        return stored.Text is { } text
            ? ProfileTextResponse.Of(text, languages.Read, stored.Version)
            : ProfileErrors.NoText;
    }
}
