using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Translations.Contracts;

namespace Frappe.Businesses.Application.Profiles.GetProfileText;

internal sealed class GetProfileTextHandler(
    IGetProfileTextQueryService texts,
    ITranslationsFacade translations,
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

        if (stored.Text is not { } text)
            return ProfileErrors.NoText;

        var languages = await translations.ListLanguagesAsync(text.Language.Value, cancellationToken);
        return languages.IsSuccess ? ProfileTextResponse.Of(text, languages.Value, stored.Version) : languages.Error;
    }
}
