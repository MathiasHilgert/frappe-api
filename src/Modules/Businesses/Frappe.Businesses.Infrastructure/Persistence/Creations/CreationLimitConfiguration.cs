using Frappe.Businesses.Domain.Creations;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Businesses.Infrastructure.Persistence.Creations;

internal sealed class CreationLimitConfiguration : IEntityTypeConfiguration<CreationLimit>
{
    public void Configure(EntityTypeBuilder<CreationLimit> builder)
    {
        builder.ToTable("creation_limits");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(limit => limit.Id);
        builder.Property(limit => limit.Id).HasColumnName("person_id");
    }
}
