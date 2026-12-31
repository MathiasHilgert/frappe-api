using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Holidays;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Timetables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Schedules;

internal sealed class ScheduleConfiguration : IEntityTypeConfiguration<Schedule>
{
    public void Configure(EntityTypeBuilder<Schedule> builder)
    {
        builder.ToTable("schedules", table =>
            table.HasCheckConstraint("ck_schedules_next", "(next_week IS NULL) = (next_week_from IS NULL)")
        );
        builder.Property(schedule => schedule.Hours).HasColumnName("week");
        builder.Property(schedule => schedule.HoursLookedAtWith).HasColumnName("week_day_ends_at");
        builder.Property(schedule => schedule.NextHours).HasColumnName("next_week");
        builder.Property(schedule => schedule.NextHoursFrom).HasColumnName("next_week_from");
        builder.HasKey(schedule => schedule.Id);
        builder
            .HasOne<Branch>()
            .WithOne()
            .HasForeignKey<Schedule>(schedule => schedule.Id)
            .OnDelete(DeleteBehavior.Cascade);
        builder.OwnsMany(schedule => schedule.Rules, KeepRules);
        builder.OwnsMany(schedule => schedule.Dates, KeepDates);
        builder.OwnsMany(schedule => schedule.Periods, KeepPeriods);
        builder.Navigation(schedule => schedule.Periods).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.OwnsMany(schedule => schedule.Stops, KeepStops);
        builder.Navigation(schedule => schedule.Stops).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.OwnsMany(schedule => schedule.Live, KeepLive);
        builder.Navigation(schedule => schedule.Dates).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(schedule => schedule.Live).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(schedule => schedule.Rules).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void KeepRules(OwnedNavigationBuilder<Schedule, DayRule> rules)
    {
        rules.ToTable("day_rules");
        rules.WithOwner().HasForeignKey("schedule_id");
        rules.HasKey("schedule_id", nameof(DayRule.From));
        rules.Property(rule => rule.From).HasColumnName("from_day");
        rules.Property(rule => rule.Zone).HasColumnName("time_zone").HasMaxLength(LocalZone.MaxLength);
    }

    private static void KeepDates(OwnedNavigationBuilder<Schedule, SpecialDate> dates)
    {
        dates.ToTable("special_dates");
        dates.WithOwner().HasForeignKey("schedule_id");
        dates.HasKey("schedule_id", nameof(SpecialDate.Day));
        dates.Property(date => date.Plan).HasColumnName("hours");
        dates.Property(date => date.Calendar).HasMaxLength(HolidayName.MaxCalendar);
        dates.Property(date => date.HolidayKey).HasMaxLength(HolidayName.MaxKey);
        dates.Ignore(date => date.Answers);
        dates.HasOne<ClosingReason>().WithMany().HasForeignKey(date => date.Reason);
    }

    private static void KeepPeriods(OwnedNavigationBuilder<Schedule, Period> periods)
    {
        periods.ToTable("periods", table =>
        {
            table.HasCheckConstraint("ck_periods_order", "final_day >= first_day");
            table.HasCheckConstraint("ck_periods_week_ends", "week IS NULL OR final_day IS NOT NULL");
        });
        periods.WithOwner().HasForeignKey("schedule_id");
        periods.HasKey("schedule_id", nameof(Period.Id));
        periods.Property(period => period.Id).ValueGeneratedNever();
        periods.Property(period => period.LastDay).HasColumnName("final_day");
        periods.Property(period => period.Hours).HasColumnName("week");
        periods.Ignore(period => period.Days);
        periods.HasOne<ClosingReason>().WithMany().HasForeignKey(period => period.Reason);
    }

    private static void KeepStops(OwnedNavigationBuilder<Schedule, Stop> stops)
    {
        stops.ToTable("stops", table =>
        {
            table.HasCheckConstraint("ck_stops_order", "final_day >= first_day");
            table.HasCheckConstraint("ck_stops_weekday", "weekday BETWEEN 1 AND 7");
            table.HasCheckConstraint("ck_stops_once", "weekday IS NOT NULL OR final_day = first_day");
            table.HasCheckConstraint("ck_stops_hours", "starts_at <> ends_at");
        });
        stops.WithOwner().HasForeignKey("schedule_id");
        stops.HasKey("schedule_id", nameof(Stop.Id));
        stops.Property(stop => stop.Id).ValueGeneratedNever();

        // Monday is 1 and Sunday is 7, as everywhere but in .NET.
        stops
            .Property(stop => stop.Weekday)
            .HasConversion(day => day == DayOfWeek.Sunday ? 7 : (short)day!, stored => (DayOfWeek)(stored % 7));
        stops.Property(stop => stop.LastDay).HasColumnName("final_day");
        stops.Property(stop => stop.From).HasColumnName("starts_at");
        stops.Property(stop => stop.To).HasColumnName("ends_at");
        stops.Property(stop => stop.Locality).HasColumnName("locality_code").HasMaxLength(LocalityCode.MaxLength);
        stops.PrimitiveCollection(stop => stop.Cancelled);
        stops.Ignore(stop => stop.Shift);
        stops.Ignore(stop => stop.Root);
    }

    private static void KeepLive(OwnedNavigationBuilder<Schedule, LiveChange> live)
    {
        live.ToTable("live_changes", table => table.HasCheckConstraint("ck_live_changes_order", "ends_at > starts_at"));
        live.WithOwner().HasForeignKey("schedule_id");
        live.HasKey("schedule_id", nameof(LiveChange.Id));
        live.Property(change => change.Id).ValueGeneratedNever();
        live.Property(change => change.Service).HasMaxLength(10);
        live.Property(change => change.From).HasColumnName("starts_at");
        live.Property(change => change.Until).HasColumnName("ends_at");
        live.Ignore(change => change.End);
        live.HasOne<ClosingReason>().WithMany().HasForeignKey(change => change.Reason);
    }
}
