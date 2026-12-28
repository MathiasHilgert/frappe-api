using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Profiles.WriteProfileTranslation.WriteProfileTranslation;

namespace Frappe.Businesses.Presentation.Profiles.WriteProfileTranslation;

internal sealed class WriteProfileTranslationEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPut(
                "/profile/{text}/translations/{language}",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    string text,
                    string language,
                    WriteProfileTranslationRequest request,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (ProfileTextNames.Find(text) is not { } which)
                        return Result.Failure(ProfileErrors.UnknownText).ToNoContent();

                    var command = request.ToCommand(which, language);
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToNoContent();
                }
            )
            .RequireIfMatch();
}
