using Frappe.Platform.Persistence;
using Frappe.Widgets.Domain.Materials;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Widgets.Infrastructure.Persistence.Materials;

internal sealed class MaterialPriceConfiguration : IEntityTypeConfiguration<MaterialPrice>
{
    public void Configure(EntityTypeBuilder<MaterialPrice> builder)
    {
        builder.ToTable("material_prices");
        builder.IsGlobal(GlobalAccess.ReadWrite);
        builder.HasKey(price => price.Id);
        builder.Property(price => price.Id).HasMaxLength(40);
        builder.Property(price => price.PerKilo).HasPrecision(12, 2);
        builder.Property(price => price.AnnouncedPerKilo).HasPrecision(12, 2);
    }
}
