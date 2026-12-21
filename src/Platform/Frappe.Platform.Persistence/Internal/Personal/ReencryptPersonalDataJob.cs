using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Primitives;
using Frappe.Platform.Scheduling;

namespace Frappe.Platform.Persistence.Internal.Personal;

/// <summary>
/// After a key rotation, protects old values with the current key. A key may be retired once this succeeds and no
/// inactive tenant holds values of it: the job visits the active ones, each under its own row-level security, and once the rows of no tenant.
/// </summary>
[Schedule("0 30 3 * * ?"), Global]
internal sealed class ReencryptPersonalDataJob(
    ITenantDirectory tenants,
    PersonalColumnCatalog catalog,
    PersonalDataReencryptor reencryptor
) : IJob
{
    private const int PageSize = 500;

    public async ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken)
    {
        if (catalog.Columns.Count == 0)
            return Result.Success;

        var unreadable = 0;
        foreach (var column in catalog.Columns.Where(column => column.IsOfNoTenant))
            unreadable += await reencryptor.ReencryptAsync(column, tenant: null, cancellationToken);

        var ofTenants = catalog.Columns.Where(column => !column.IsOfNoTenant).ToList();
        TenantId? last = null;
        while (true)
        {
            var page = await tenants.ListActiveAsync(last, PageSize, cancellationToken);
            foreach (var tenant in page)
            foreach (var column in ofTenants)
                unreadable += await reencryptor.ReencryptAsync(column, tenant, cancellationToken);

            if (page.Count < PageSize)
                break;

            last = page[^1];
        }

        // The rest was renewed. The failure keeps the old key from being retired and raises the alert of jobs.
        return unreadable == 0 ? Result.Success : PersistenceErrors.PersonalDataUnreadable;
    }
}
