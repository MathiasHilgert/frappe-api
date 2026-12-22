using Frappe.Identity.Application.Legal;
using Frappe.Identity.Application.Legal.GetLegalDocument;
using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Identity.Application.Legal.GetLegalDocument.GetLegalDocument;

namespace Frappe.Identity.Presentation.Legal.GetLegalDocument;

internal sealed class GetLegalDocumentEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/legal-documents/{document}",
                async Task<Results<Ok<LegalDocumentResponse>, ValidationProblem, ProblemHttpResult>> (
                    string document,
                    HttpResponse response,
                    IQueryHandler<Query, Result<LegalDocumentResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (LegalDocumentNames.Find(document) is not { } kind)
                        return Result.Failure<LegalDocumentResponse>(LegalErrors.NotFound).ToOk();

                    var result = await handler.Handle(new Query(kind), cancellationToken);
                    if (result.IsSuccess)
                        response.Headers.ContentLanguage = result.Value.Locale;

                    return result.ToOk();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
