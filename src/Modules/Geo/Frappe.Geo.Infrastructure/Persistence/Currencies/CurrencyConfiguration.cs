using Frappe.Geo.Domain.Currencies;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Currencies;

internal sealed class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
{
    public void Configure(EntityTypeBuilder<Currency> builder)
    {
        builder.ToTable("currencies");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(currency => currency.Id);
        builder.Property(currency => currency.Id).HasMaxLength(3);
    }
}
