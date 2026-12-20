using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Countries;

internal sealed class DivisionKindConfiguration : IEntityTypeConfiguration<DivisionKind>
{
    public void Configure(EntityTypeBuilder<DivisionKind> builder)
    {
        builder.ToTable("division_kinds");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(kind => new { kind.Country, kind.Code });
        builder.Property(kind => kind.Country).HasMaxLength(2);
        builder.Property(kind => kind.Code).HasMaxLength(40);
        builder.HasOne<Country>().WithMany().HasForeignKey(kind => kind.Country).OnDelete(DeleteBehavior.Restrict);
    }
}
