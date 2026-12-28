using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

internal sealed class OwnershipTransferConfiguration : IEntityTypeConfiguration<OwnershipTransfer>
{
    public void Configure(EntityTypeBuilder<OwnershipTransfer> builder)
    {
        builder.ToTable("ownership_transfers");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(transfer => transfer.Id);
        builder.HasOne<Business>().WithMany().HasForeignKey(transfer => transfer.BusinessId);
    }
}
