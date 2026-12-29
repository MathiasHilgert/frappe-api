using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Schedules;

internal sealed class ScheduleConfiguration : IEntityTypeConfiguration<Schedule>
{
    public void Configure(EntityTypeBuilder<Schedule> builder)
    {
        builder.ToTable("schedules");
        builder.Property(schedule => schedule.Hours).HasColumnName("week");
        builder.HasKey(schedule => schedule.Id);
        builder
            .HasOne<Branch>()
            .WithOne()
            .HasForeignKey<Schedule>(schedule => schedule.Id)
            .OnDelete(DeleteBehavior.Cascade);
        builder.OwnsMany(
            schedule => schedule.Rules,
            rules =>
            {
                rules.ToTable("day_rules");
                rules.WithOwner().HasForeignKey("schedule_id");
                rules.HasKey("schedule_id", nameof(DayRule.From));
                rules.Property(rule => rule.From).HasColumnName("from_day");
                rules.Property(rule => rule.Zone).HasColumnName("time_zone").HasMaxLength(LocalZone.MaxLength);
            }
        );
        builder.Navigation(schedule => schedule.Rules).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
