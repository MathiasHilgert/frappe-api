using Frappe.Audit.Domain.Retention;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Audit.Infrastructure.Persistence.Retention;

internal sealed class PurgeConfiguration : IEntityTypeConfiguration<Purge>
{
    public void Configure(EntityTypeBuilder<Purge> builder)
    {
        builder.ToTable("purges");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(purge => purge.Id);
        builder.Ignore(purge => purge.Period);
        builder.HasIndex(purge => purge.PlannedAt).HasFilter("purged_at IS NULL");
    }
}
