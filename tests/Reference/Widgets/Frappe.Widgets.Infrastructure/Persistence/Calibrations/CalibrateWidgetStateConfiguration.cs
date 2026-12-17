using Frappe.Widgets.Application.Calibrations.CalibrateWidget;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Widgets.Infrastructure.Persistence.Calibrations;

internal sealed class CalibrateWidgetStateConfiguration : IEntityTypeConfiguration<CalibrateWidgetState>
{
    public void Configure(EntityTypeBuilder<CalibrateWidgetState> builder)
    {
        builder.ToTable("calibrate_widget_sagas");
        builder.HasKey(state => state.Id);
        builder.HasIndex(state => state.CalibrationId).IsUnique();
    }
}
