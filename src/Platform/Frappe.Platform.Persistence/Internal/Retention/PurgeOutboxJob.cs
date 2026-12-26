using Frappe.Platform.Messaging;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;

namespace Frappe.Platform.Persistence.Internal.Retention;

/// <summary>Deletes outbox rows 7 days after they were published. A row that was never published stays, and so does a
/// scheduled message until 7 days after it was due.</summary>
[Schedule("0 */10 * * * ?"), Global]
internal sealed class PurgeOutboxJob(MessageCatalog catalog, ExpiredRows expired) : IJob
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var before = context.ScheduledAt - Retention;
        foreach (var module in catalog.Modules)
        {
            await expired.DeleteAsync(
                Sql.Table(module, MessagingTables.Outbox),
                "published_at < $1 AND (deliver_at IS NULL OR deliver_at < $1)",
                before,
                tenant: null,
                cancellationToken
            );
        }

        return Result.Success;
    }
}
