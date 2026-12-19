using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Countries;

internal sealed class CountryTimeZoneConfiguration : IEntityTypeConfiguration<CountryTimeZone>
{
    public void Configure(EntityTypeBuilder<CountryTimeZone> builder)
    {
        builder.ToTable("country_time_zones");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(zone => new { zone.Country, zone.Zone });
        builder.Property(zone => zone.Country).HasMaxLength(2);
        builder.Property(zone => zone.Zone).HasMaxLength(64);
        builder.HasOne<Country>().WithMany().HasForeignKey(zone => zone.Country).OnDelete(DeleteBehavior.Restrict);
    }
}
