using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Businesses.Infrastructure.Persistence.Profiles;

internal sealed class BusinessCardConfiguration : IEntityTypeConfiguration<BusinessCard>
{
    public void Configure(EntityTypeBuilder<BusinessCard> builder)
    {
        builder.ToTable("cards");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(card => card.BusinessId);
        builder.Property(card => card.Name).HasMaxLength(BusinessName.MaxLength);
        builder.Property(card => card.MainType).HasMaxLength(BusinessTypeCode.MaxLength);
        builder.Property(card => card.Language).HasMaxLength(Locale.MaxLength);
        builder.HasOne<Business>().WithOne().HasForeignKey<BusinessCard>(card => card.BusinessId);
        builder
            .HasOne<BusinessType>()
            .WithMany()
            .HasForeignKey(card => card.MainType)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
