using Frappe.Branches.Domain.Attention;
using Frappe.Branches.Domain.Branches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Attention;

internal sealed class BranchAttentionConfiguration : IEntityTypeConfiguration<BranchAttention>
{
    public void Configure(EntityTypeBuilder<BranchAttention> builder)
    {
        builder.ToTable("branch_attention");
        builder.HasKey(attention => attention.Id);
        builder
            .HasOne<Branch>()
            .WithOne()
            .HasForeignKey<BranchAttention>(attention => attention.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
