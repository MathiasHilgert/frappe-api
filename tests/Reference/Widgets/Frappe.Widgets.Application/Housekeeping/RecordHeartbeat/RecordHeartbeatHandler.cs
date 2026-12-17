using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Application.Housekeeping.RecordHeartbeat;

internal sealed class RecordHeartbeatHandler(IAfterCommit afterCommit) : ICommandHandler<RecordHeartbeat, Result>
{
    public ValueTask<Result> Handle(RecordHeartbeat command, CancellationToken cancellationToken)
    {
        afterCommit.Run(() => WidgetsTelemetry.Heartbeats.Add(1));
        return ValueTask.FromResult(Result.Success);
    }
}
