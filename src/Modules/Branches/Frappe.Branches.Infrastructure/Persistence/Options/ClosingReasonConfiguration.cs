using Frappe.Branches.Domain.Options;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Options;

internal sealed class ClosingReasonConfiguration : IEntityTypeConfiguration<ClosingReason>
{
    public void Configure(EntityTypeBuilder<ClosingReason> builder)
    {
        builder.ToTable("closing_reasons");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(reason => reason.Id);
        builder.Property(reason => reason.Id).HasMaxLength(OptionCode.MaxLength);
    }
}
