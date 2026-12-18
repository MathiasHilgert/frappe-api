using Frappe.Geo.Domain.Addresses;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Addresses;

internal sealed class AddressUsageConfiguration : IEntityTypeConfiguration<AddressUsage>
{
    public void Configure(EntityTypeBuilder<AddressUsage> builder)
    {
        builder.ToTable("address_usage");
        builder.IsGlobal(GlobalAccess.ReadWrite);
        builder.HasKey(usage => new
        {
            usage.Day,
            usage.Operation,
            usage.Provider,
        });
        builder.Property(usage => usage.Operation).HasMaxLength(20);
        builder.Property(usage => usage.Provider).HasMaxLength(40);
        builder.Property(usage => usage.Count);
    }
}
