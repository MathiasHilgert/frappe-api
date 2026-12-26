using Frappe.Platform.Messaging;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;

namespace Frappe.Platform.Persistence.Internal.Retention;

/// <summary>Deletes what consumers remember, once no message can be replayed any more.</summary>
[Schedule("0 5/10 * * * ?"), Global]
internal sealed class PurgeInboxJob(MessageCatalog catalog, ExpiredRows expired) : IJob
{
    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var before = context.ScheduledAt - InboxMemory.Length;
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
