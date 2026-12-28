using Frappe.Businesses.Application.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Query = Frappe.Businesses.Application.Businesses.GetBusiness.GetBusiness;

namespace Frappe.Businesses.Presentation.Businesses.GetBusiness;

internal sealed class GetBusinessEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(
            "/",
            async Task<Results<Ok<BusinessResponse>, ValidationProblem, ProblemHttpResult>> (
                HttpResponse response,
                ICurrentLocale current,
                IQueryHandler<Query, Result<BusinessResponse>> handler,
                CancellationToken cancellationToken
            ) =>
            {
                var result = await handler.Handle(new Query(), cancellationToken);
                if (result.IsSuccess)
                    response.Headers.ContentLanguage = current.Reader.Value;

                return result.ToOk();
            }
        );
}
