using Frappe.Branches.Domain.Options;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Options;

internal sealed class TagGroupConfiguration : IEntityTypeConfiguration<TagGroup>
{
    public void Configure(EntityTypeBuilder<TagGroup> builder)
    {
        builder.ToTable("tag_groups");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(group => group.Id);
        builder.Property(group => group.Id).HasMaxLength(TagGroupCode.MaxLength);
    }
}
