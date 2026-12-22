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

/// <summary>The words somebody accepted, long after they were replaced.</summary>
internal sealed class GetLegalDocumentVersionEndpoint : IGlobalEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
                "/legal-documents/{document}/versions/{version}",
                async Task<Results<Ok<LegalDocumentResponse>, ValidationProblem, ProblemHttpResult>> (
                    string document,
                    string version,
                    HttpResponse response,
                    IQueryHandler<Query, Result<LegalDocumentResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    // A version nobody could have published is one that does not exist.
                    var named = DocumentVersion.Create(version);
                    if (LegalDocumentNames.Find(document) is not { } kind || named.IsFailure)
                        return Result.Failure<LegalDocumentResponse>(LegalErrors.NotFound).ToOk();

                    var result = await handler.Handle(new Query(kind, named.Value), cancellationToken);
                    if (result.IsSuccess)
                        response.Headers.ContentLanguage = result.Value.Locale;

                    return result.ToOk();
                }
            )
            .WithMetadata(ProblemBody.Response(StatusCodes.Status404NotFound));
}
