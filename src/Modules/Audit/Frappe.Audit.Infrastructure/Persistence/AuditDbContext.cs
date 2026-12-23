using Frappe.Audit.Domain.Erasures;
using Frappe.Audit.Domain.Inspections;
using Frappe.Audit.Domain.Retention;
using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Audit.Infrastructure.Persistence;

/// <summary>What was done with the audit. The audit itself is of the platform, which writes it.</summary>
internal sealed class AuditDbContext(DbContextOptions<AuditDbContext> options)
    : ModuleDbContext(options, schema: "audit")
{
    public DbSet<Inspection> Inspections => Set<Inspection>();

    public DbSet<Erasure> Erasures => Set<Erasure>();

    public DbSet<Purge> Purges => Set<Purge>();

    public DbSet<Verification> Verifications => Set<Verification>();
}
