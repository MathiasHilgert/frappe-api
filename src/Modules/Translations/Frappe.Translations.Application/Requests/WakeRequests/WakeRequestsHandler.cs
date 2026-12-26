using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Translations.Application.Ports;

namespace Frappe.Translations.Application.Requests.WakeRequests;

internal sealed class WakeRequestsHandler(ITranslationRequestRepository requests, IRequestAlarm alarm)
    : ICommandHandler<WakeRequests, Result>
{
    // One transaction, so a bounded batch: what is left waits for the next tick.
    private const int BatchSize = 100;

    /// <summary>
    /// The platform sends a lost message again for a day. Before that the alarm may still come, and with a second one the
    /// request would be tried twice each time.
    /// </summary>
    private static readonly TimeSpan LostAfter = TimeSpan.FromDays(1);

    public async ValueTask<Result> Handle(WakeRequests command, CancellationToken cancellationToken)
    {
        var lost = await requests.ListDueBeforeAsync(command.AsOf - LostAfter, BatchSize, cancellationToken);
        foreach (var request in lost)
        {
            request.Wake(command.AsOf);
            alarm.Set(request);
        }

        return Result.Success;
    }
}
