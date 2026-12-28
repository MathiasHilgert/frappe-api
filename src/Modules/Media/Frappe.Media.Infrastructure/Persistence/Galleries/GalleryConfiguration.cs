using Frappe.Media.Domain.Galleries;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Media.Infrastructure.Persistence.Galleries;

internal sealed class GalleryConfiguration : IEntityTypeConfiguration<Gallery>
{
    public void Configure(EntityTypeBuilder<Gallery> builder)
    {
        builder.ToTable("galleries");
        builder.HasKey(gallery => gallery.Id);
        builder.Ignore(gallery => gallery.IsOpen);
        builder.Ignore(gallery => gallery.State);
    }
}
