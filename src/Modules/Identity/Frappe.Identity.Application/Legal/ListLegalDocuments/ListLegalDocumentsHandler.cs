using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Legal.ListLegalDocuments;

internal sealed class ListLegalDocumentsHandler(ICurrentLegalDocuments documents, TimeProvider time)
    : IQueryHandler<ListLegalDocuments, Result<OffsetPage<LegalDocumentSummary>>>
{
    public async ValueTask<Result<OffsetPage<LegalDocumentSummary>>> Handle(
        ListLegalDocuments query,
        CancellationToken cancellationToken
    )
    {
        LegalDocumentSummary[] all =
        [
            .. (await documents.ListAsync(time.GetUtcNow(), cancellationToken))
                .Select(one => new LegalDocumentSummary(
                    LegalDocumentNames.Of(one.Kind),
                    one.Version.Value,
                    one.PublishedAt
                ))
                .OrderBy(one => one.Document, StringComparer.Ordinal),
        ];
        return OffsetPage.From([.. all.Skip(query.Page.Skip).Take(query.Page.PageSize)], query.Page, all.Length);
    }
}
