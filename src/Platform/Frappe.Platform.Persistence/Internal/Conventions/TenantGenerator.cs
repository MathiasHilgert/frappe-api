using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace Frappe.Platform.Persistence.Internal.Conventions;

/// <summary>
/// The tenant of the unit of work, for a row that points to another, or that another points to, with its tenant. With
/// no tenant it is empty, and saving it is refused as for any other row.
/// </summary>
internal sealed class TenantGenerator : ValueGenerator<Guid>
{
    public override bool GeneratesTemporaryValues => false;

    public override Guid Next(EntityEntry entry) => ((ModuleDbContext)entry.Context).CurrentTenantId;
}
