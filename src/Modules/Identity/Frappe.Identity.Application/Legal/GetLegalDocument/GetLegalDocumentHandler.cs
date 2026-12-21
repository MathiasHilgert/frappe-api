using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Legal.GetLegalDocument;

internal sealed class GetLegalDocumentHandler(
    IGetLegalDocumentQueryService documents,
    ICurrentLocale current,
    TimeProvider time
) : IQueryHandler<GetLegalDocument, Result<LegalDocumentResponse>>
{
    private static readonly Locale English = Locale.Create("en").Value;

    public async ValueTask<Result<LegalDocumentResponse>> Handle(
        GetLegalDocument query,
        CancellationToken cancellationToken
    )
    {
        var found = await documents.GetAsync(query.Kind, query.Version, time.GetUtcNow(), cancellationToken);
        if (found is null)
            return LegalErrors.NotFound;

        var locale = Closest(found.Text, current.Locale) ?? Closest(found.Text, English) ?? First(found.Text);
        return new LegalDocumentResponse(
            LegalDocumentNames.Of(query.Kind),
            found.Version,
            found.PublishedAt,
            locale,
            found.Text.In(locale)!
        );
    }

    /// <summary>The language the text has: the one asked for, or the closest more general one.</summary>
    private static string? Closest(LocalizedText text, Locale wanted)
    {
        for (var candidate = wanted; candidate is not null; candidate = candidate.Parent)
        {
            if (text.In(candidate.Value) is not null)
                return candidate.Value;
        }

        return null;
    }

    private static string First(LocalizedText text) => text.Translations.Keys.Order(StringComparer.Ordinal).First();
}
