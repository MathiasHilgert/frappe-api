using Frappe.Platform.Persistence;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Widgets.Infrastructure.Persistence.Widgets;

internal sealed class WidgetConfiguration : IEntityTypeConfiguration<Widget>
{
    public void Configure(EntityTypeBuilder<Widget> builder)
    {
        builder.ToTable("widgets");
        builder.HasKey(widget => widget.Id);
        builder.Property(widget => widget.Name).HasMaxLength(WidgetName.MaxLength);
        builder.Property(widget => widget.PhotoLargeUrl).HasMaxLength(500);
        builder.Property(widget => widget.PhotoSmallUrl).HasMaxLength(500);
        builder.HasPersonalLookup(widget => widget.Contact);
        builder.OwnsMany(
            widget => widget.Parts,
            parts =>
            {
                parts.ToTable("widget_parts");
                parts.WithOwner().HasForeignKey("widget_id");
                parts.HasKey(part => part.Id);
                parts.Property(part => part.Name).HasMaxLength(WidgetName.MaxLength);
            }
        );
        builder.Navigation(widget => widget.Parts).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(widget => widget.Name).IsUnique().HasDatabaseName(WidgetsConstraints.UniqueName);
    }
}
