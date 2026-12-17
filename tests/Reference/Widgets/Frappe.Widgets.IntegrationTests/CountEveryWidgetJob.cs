using Frappe.Platform.Scheduling;
using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A global job that breaks the rule and reads business data, without even the query filter.</summary>
[Schedule("0 0 0 1 1 ?"), Global]
internal sealed class CountEveryWidgetJob(WidgetsDbContext database) : IJob
{
    public const string Name = "platform.count_every_widget";

    public static int? Seen { get; private set; }

    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        Seen = await database.Widgets.IgnoreQueryFilters().CountAsync(cancellationToken);
        return Result.Success;
    }
}
