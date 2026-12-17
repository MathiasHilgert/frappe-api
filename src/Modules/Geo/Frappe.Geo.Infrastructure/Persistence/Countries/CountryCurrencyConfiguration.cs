using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Currencies;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Countries;

internal sealed class CountryCurrencyConfiguration : IEntityTypeConfiguration<CountryCurrency>
{
    public void Configure(EntityTypeBuilder<CountryCurrency> builder)
    {
        builder.ToTable("country_currencies");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(accepted => new { accepted.Country, accepted.Currency });
        builder.Property(accepted => accepted.Country).HasMaxLength(2);
        builder.Property(accepted => accepted.Currency).HasMaxLength(3);
        builder
            .HasOne<Country>()
            .WithMany()
            .HasForeignKey(accepted => accepted.Country)
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<Currency>()
            .WithMany()
            .HasForeignKey(accepted => accepted.Currency)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
