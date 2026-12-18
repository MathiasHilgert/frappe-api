using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;
using Microsoft.Extensions.Logging;
using Command = Frappe.Geo.Application.Holidays.RefreshHolidays.RefreshHolidays;

namespace Frappe.Geo.Presentation.Holidays.RefreshHolidays;

/// <summary>
/// Every hour, so a new deployment has its holidays within the hour and a decree shows the same day. A calendar the
/// job refused to change fails the run, which is what alerts; the log says which calendar, why, and the version of
/// the source a person accepts to let it through.
/// </summary>
[Schedule("0 0 * * * ?"), Global]
internal sealed partial class RefreshHolidaysJob(
    ICommandHandler<Command, Result> handler,
    ILogger<RefreshHolidaysJob> logger
) : IJob
{
    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new(context.ScheduledAt), cancellationToken);
        if (result.IsFailure)
            Held(logger, result.Error.Code, result.Error.Message);

        return result;
    }

    [LoggerMessage(LogLevel.Error, "Holidays were not refreshed ({Code}): {Problem}")]
    private static partial void Held(ILogger logger, string code, string problem);
}
