using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Businesses.Infrastructure.Persistence.Types;

internal sealed class BusinessTypeConfiguration : IEntityTypeConfiguration<BusinessType>
{
    public void Configure(EntityTypeBuilder<BusinessType> builder)
    {
        builder.ToTable("business_types");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(type => type.Id);
        builder.Property(type => type.Id).HasMaxLength(BusinessTypeCode.MaxLength);
    }
}
