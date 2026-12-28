using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Businesses.Application.Profiles.DeleteProfileTranslation.DeleteProfileTranslation;

namespace Frappe.Businesses.Presentation.Profiles.DeleteProfileTranslation;

internal sealed class DeleteProfileTranslationEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "/profile/{text}/translations/{language}",
                async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> (
                    string text,
                    string language,
                    ICommandHandler<Command, Result> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (ProfileTextNames.Find(text) is not { } which)
                        return Result.Failure(ProfileErrors.UnknownText).ToNoContent();

                    var v = new RequestValidator();
                    var from = v.Field("language", Locale.Create(language));
                    var command = v.Build(() => new Command(which, from));
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToNoContent();
                }
            )
            .RequireIfMatch();
}
