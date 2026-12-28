using Frappe.Businesses.Application.Profiles.GetProfileText;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Businesses.Application.Profiles.GetProfileText.GetProfileText;

namespace Frappe.Businesses.Presentation.Profiles.GetProfileText;

internal sealed class GetProfileTextEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/profile/{text}",
            async Task<Results<Ok<ProfileTextResponse>, ValidationProblem, ProblemHttpResult>> (
                string text,
                HttpResponse response,
                IQueryHandler<Query, Result<ProfileTextResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                if (ProfileTextNames.Find(text) is not { } which)
                    return Result.Failure<ProfileTextResponse>(ProfileErrors.UnknownText).ToOk();

                var result = await handler.Handle(new Query(which), cancellationToken);
                if (result.IsSuccess)
                    response.Headers.ContentLanguage = result.Value.Language;

                return result.ToOk();
            }
        );
}
