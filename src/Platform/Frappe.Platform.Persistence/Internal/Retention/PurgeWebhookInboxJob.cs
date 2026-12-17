using Frappe.Platform.Messaging;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;

namespace Frappe.Platform.Persistence.Internal.Retention;

/// <summary>Deletes webhook notifications 7 days after they arrived, processed or refused. One still waiting stays.</summary>
[Schedule("0 20 * * * ?"), Global]
internal sealed class PurgeWebhookInboxJob(MessageCatalog catalog, ExpiredRows expired) : IJob
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var before = context.ScheduledAt - Retention;
        foreach (var module in catalog.Modules)
        {
            await expired.DeleteAsync(
                Sql.Table(module, MessagingTables.WebhookInbox),
                "received_at < $1 AND (processed_at IS NOT NULL OR error IS NOT NULL)",
                before,
                tenant: null,
                cancellationToken
            );
        }

        return Result.Success;
    }
}
