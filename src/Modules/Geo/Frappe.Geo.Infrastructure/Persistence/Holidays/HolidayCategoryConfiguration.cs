using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Holidays;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Holidays;

internal sealed class HolidayCategoryConfiguration : IEntityTypeConfiguration<HolidayCategory>
{
    public void Configure(EntityTypeBuilder<HolidayCategory> builder)
    {
        builder.ToTable("holiday_categories");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(category => new { category.Country, category.Code });
        builder.Property(category => category.Country).HasMaxLength(2);
        builder.Property(category => category.Code).HasMaxLength(40);
        builder
            .HasOne<Country>()
            .WithMany()
            .HasForeignKey(category => category.Country)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
