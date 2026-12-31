using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Options;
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
        builder.OwnsMany(
            schedule => schedule.Dates,
            dates =>
            {
                dates.ToTable("special_dates");
                dates.WithOwner().HasForeignKey("schedule_id");
                dates.HasKey("schedule_id", nameof(SpecialDate.Day));
                dates.Property(date => date.Plan).HasColumnName("hours");
                dates.HasOne<ClosingReason>().WithMany().HasForeignKey(date => date.Reason);
            }
        );
        builder.OwnsMany(
            schedule => schedule.Live,
            live =>
            {
                live.ToTable("live_changes", table =>
                    table.HasCheckConstraint("ck_live_changes_order", "ends_at > starts_at")
                );
                live.WithOwner().HasForeignKey("schedule_id");
                live.HasKey("schedule_id", nameof(LiveChange.Id));
                live.Property(change => change.Id).ValueGeneratedNever();
                live.Property(change => change.Service).HasMaxLength(10);
                live.Property(change => change.From).HasColumnName("starts_at");
                live.Property(change => change.Until).HasColumnName("ends_at");
                live.Ignore(change => change.End);
                live.HasOne<ClosingReason>().WithMany().HasForeignKey(change => change.Reason);
            }
        );
        builder.Navigation(schedule => schedule.Dates).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(schedule => schedule.Live).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(schedule => schedule.Rules).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
