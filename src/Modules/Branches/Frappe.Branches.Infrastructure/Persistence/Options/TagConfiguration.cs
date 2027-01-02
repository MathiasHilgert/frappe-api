using Frappe.Branches.Domain.Options;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Options;

internal sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("tags");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(tag => tag.Id);
        builder.Property(tag => tag.Id).HasMaxLength(OptionCode.MaxLength);
        builder.Property(tag => tag.Group).HasColumnName("tag_group").HasMaxLength(TagGroupCode.MaxLength);
        builder.HasOne<TagGroup>().WithMany().HasForeignKey(tag => tag.Group).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(tag => tag.Group).IsCreatedConcurrently();
    }
}
