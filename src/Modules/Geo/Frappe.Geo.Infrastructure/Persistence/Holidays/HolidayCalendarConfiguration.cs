using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Holidays;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Holidays;

internal sealed class HolidayCalendarConfiguration : IEntityTypeConfiguration<HolidayCalendar>
{
    public void Configure(EntityTypeBuilder<HolidayCalendar> builder)
    {
        builder.ToTable("holiday_calendars");
        builder.IsGlobal(GlobalAccess.ReadWrite);
        builder.HasKey(calendar => calendar.Id);
        builder.Property(calendar => calendar.Id).HasMaxLength(60);
        builder.Property(calendar => calendar.Country).HasMaxLength(2);
        builder.Property(calendar => calendar.Division).HasMaxLength(40);
        builder.Property(calendar => calendar.Year);
        builder.Property(calendar => calendar.Place).HasMaxLength(40);
        builder.HasIndex(calendar => new { calendar.Place, calendar.Year });
        builder.HasIndex(calendar => new { calendar.Division, calendar.Country }).IsCreatedConcurrently();
        builder.Property(calendar => calendar.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(calendar => calendar.Source).HasMaxLength(300);
        builder.Property(calendar => calendar.SourceVersion).HasMaxLength(80);
        builder
            .HasOne<Country>()
            .WithMany()
            .HasForeignKey(calendar => calendar.Country)
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<Division>()
            .WithMany()
            .HasForeignKey(calendar => new { calendar.Division, calendar.Country })
            .HasPrincipalKey(division => new { division.Id, division.Country })
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasMany(calendar => calendar.Holidays)
            .WithOne()
            .HasForeignKey(holiday => holiday.Calendar)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(calendar => calendar.Holidays).UsePropertyAccessMode(PropertyAccessMode.Field);
        // The id is the place and the year, so it is what keeps one calendar per place and year.
    }
}
