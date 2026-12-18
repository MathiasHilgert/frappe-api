using Frappe.Geo.Domain.Holidays;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Holidays;

internal sealed class HolidayConfiguration : IEntityTypeConfiguration<Holiday>
{
    public void Configure(EntityTypeBuilder<Holiday> builder)
    {
        builder.ToTable("holidays");
        builder.IsGlobal(GlobalAccess.ReadWrite);
        builder.HasKey(holiday => new { holiday.Calendar, holiday.Key });
        builder.Property(holiday => holiday.Calendar).HasMaxLength(60);
        builder.Property(holiday => holiday.Key).HasMaxLength(80);
        builder.Property(holiday => holiday.Category).HasMaxLength(40);
        builder.Property(holiday => holiday.Community).HasMaxLength(40);
        builder.HasIndex(holiday => new { holiday.Calendar, holiday.Date });
    }
}
