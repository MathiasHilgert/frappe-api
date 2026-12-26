using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Translations.Application.Ports;

namespace Frappe.Translations.Application.Requests.WakeRequests;

internal sealed class WakeRequestsHandler(ITranslationRequestRepository requests, IRequestAlarm alarm)
    : ICommandHandler<WakeRequests, Result>
{
    // One transaction, so a bounded batch: what is left waits for the next tick.
    private const int BatchSize = 100;

    /// <summary>Longer than a message is delivered again for, which is about 13 minutes: before that it may still come.</summary>
    private static readonly TimeSpan LostAfter = TimeSpan.FromMinutes(30);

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
