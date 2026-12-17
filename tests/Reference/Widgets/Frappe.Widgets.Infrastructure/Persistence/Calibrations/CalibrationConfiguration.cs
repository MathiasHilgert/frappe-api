using Frappe.Widgets.Domain.Calibrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Widgets.Infrastructure.Persistence.Calibrations;

internal sealed class CalibrationConfiguration : IEntityTypeConfiguration<Calibration>
{
    public void Configure(EntityTypeBuilder<Calibration> builder)
    {
        builder.ToTable("calibrations");
        builder.HasKey(calibration => calibration.Id);
        builder.HasIndex(calibration => calibration.WidgetId);
    }
}
