using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;

namespace Frappe.Platform.Persistence.Internal.Retention;

/// <summary>
/// Deletes idempotency keys that expired. They hold responses, so they stay under row-level security and the job
/// visits each tenant in a transaction of its own: one that closed keeps its last ones otherwise.
/// </summary>
[Schedule("0 40 * * * ?"), Global]
internal sealed class PurgeIdempotencyKeysJob(ITenantDirectory tenants, ExpiredRows expired) : IJob
{
    private const int PageSize = 500;

    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        TenantId? last = null;
        while (true)
        {
            var page = await tenants.ListKeptAsync(last, PageSize, cancellationToken);
            foreach (var tenant in page)
            {
                await expired.DeleteAsync(
                    $"{PlatformSchema.Name}.{PlatformSchema.IdempotencyKeys}",
                    "expires_at < $1",
                    context.ScheduledAt,
                    tenant,
                    cancellationToken
                );
            }

            if (page.Count < PageSize)
                return Result.Success;

            last = page[^1];
        }
    }
}
