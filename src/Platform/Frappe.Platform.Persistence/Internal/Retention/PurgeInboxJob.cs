using Frappe.Platform.Messaging;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;

namespace Frappe.Platform.Persistence.Internal.Retention;

/// <summary>Deletes what consumers remember after 30 days, longer than a dead letter may wait to be replayed.</summary>
[Schedule("0 5/10 * * * ?"), Global]
internal sealed class PurgeInboxJob(MessageCatalog catalog, ExpiredRows expired) : IJob
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var before = context.ScheduledAt - Retention;
        foreach (var module in catalog.Modules)
        {
            await expired.DeleteAsync(
                Sql.Table(module, MessagingTables.Inbox),
                "processed_at < $1",
                before,
                tenant: null,
                cancellationToken
            );
            await expired.DeleteAsync(
                Sql.Table(module, MessagingTables.Watermarks),
                "updated_at < $1",
                before,
                tenant: null,
                cancellationToken
            );
        }

        return Result.Success;
    }
}
