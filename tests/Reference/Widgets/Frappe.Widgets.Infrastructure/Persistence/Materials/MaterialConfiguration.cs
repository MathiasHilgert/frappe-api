using Frappe.Platform.Persistence;
using Frappe.Widgets.Domain.Materials;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Widgets.Infrastructure.Persistence.Materials;

internal sealed class MaterialConfiguration : IEntityTypeConfiguration<Material>
{
    public void Configure(EntityTypeBuilder<Material> builder)
    {
        builder.ToTable("materials");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(material => material.Id);
        builder.Property(material => material.Id).HasMaxLength(40);
    }
}
