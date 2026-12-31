using Frappe.Branches.Application.Schedules;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Command = Frappe.Branches.Application.Holidays.AnswerHoliday.AnswerHoliday;

namespace Frappe.Branches.Presentation.Holidays.AnswerHoliday;

internal sealed class AnswerHolidayEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost(
                "/branch-holiday-answers",
                async Task<Results<Ok<GroupResponse>, ValidationProblem, ProblemHttpResult>> (
                    HolidayAnswerRequest request,
                    ICommandHandler<Command, Result<GroupResponse>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = request.ToCommand();
                    if (command.IsFailure)
                        return command.ToValidationProblem();

                    var result = await handler.Handle(command.Value, cancellationToken);
                    return result.ToOk();
                }
            )
            .RequireIdempotency();
}
