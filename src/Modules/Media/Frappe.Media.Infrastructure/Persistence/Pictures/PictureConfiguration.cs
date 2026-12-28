using Frappe.Media.Domain.Pictures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Media.Infrastructure.Persistence.Pictures;

internal sealed class PictureConfiguration : IEntityTypeConfiguration<Picture>
{
    public void Configure(EntityTypeBuilder<Picture> builder)
    {
        builder.ToTable("pictures");
        builder.HasKey(picture => picture.Id);
        builder.Property(picture => picture.State).HasMaxLength(20);
        builder.Property(picture => picture.RefusedBecause).HasMaxLength(20);
        builder.Property(picture => picture.UsedAs).HasMaxLength(PictureUse.MaxLength);

        // Everything is asked of one business, and only a unique index starts with it. With the id in it, it always is.
        builder.HasIndex(picture => new { picture.State, picture.Id }).IsUnique();
        builder.HasIndex(picture => new { picture.GoesAt, picture.Id }).IsUnique().HasFilter("goes_at IS NOT NULL");
    }
}
