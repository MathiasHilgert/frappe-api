using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Countries;

internal sealed class CountryConfiguration : IEntityTypeConfiguration<Country>
{
    public void Configure(EntityTypeBuilder<Country> builder)
    {
        builder.ToTable("countries");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(country => country.Id);
        builder.Property(country => country.Id).HasMaxLength(2);
    }
}
