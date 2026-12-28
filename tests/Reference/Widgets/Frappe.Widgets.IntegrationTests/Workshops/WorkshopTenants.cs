using Frappe.Widgets.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.IntegrationTests.Workshops;

/// <summary>Reads the database, as a real one does, and answers what the test said.</summary>
internal sealed class WorkshopTenants(WidgetsDbContext context, WorkshopWatch watch) : IWorkshops
{
    public async ValueTask<Result<Guid>> TenantOfAsync(
        Guid workshop,
        Guid caller,
        string? key,
        CancellationToken cancellationToken
    )
    {
        // What belongs to a tenant is not seen from here, whatever the query says.
        var seen = await context.Widgets.IgnoreQueryFilters().CountAsync(cancellationToken);
        return watch.Find(workshop, caller, key, seen);
    }
}
