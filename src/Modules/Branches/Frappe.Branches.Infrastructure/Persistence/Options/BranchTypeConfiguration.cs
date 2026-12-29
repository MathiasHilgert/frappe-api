using Frappe.Branches.Domain.Options;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Options;

internal sealed class BranchTypeConfiguration : IEntityTypeConfiguration<BranchType>
{
    public void Configure(EntityTypeBuilder<BranchType> builder)
    {
        builder.ToTable("branch_types");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(type => type.Id);
        builder.Property(type => type.Id).HasMaxLength(OptionCode.MaxLength);
        builder.PrimitiveCollection(type => type.Proposes).HoldsServices();
    }
}
