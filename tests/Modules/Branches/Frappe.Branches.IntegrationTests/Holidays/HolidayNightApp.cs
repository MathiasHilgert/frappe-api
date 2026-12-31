using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// It is 22:30 of a holiday in Buenos Aires, whatever hour the tests run: 01:30 of the next day in UTC.
/// </summary>
public sealed class HolidayNightApp : HolidaysApp
{
    private static readonly TimeSpan Ahead = UntilTheNight(TimeProvider.System.GetUtcNow());

    /// <summary>The day of work it is there, which is not the date of UTC any more.</summary>
    public DateOnly Tonight { get; } =
        DateOnly.FromDateTime((TimeProvider.System.GetUtcNow() + Ahead).UtcDateTime).AddDays(-1);

    /// <summary>Two fixed days to copy from: those of the days around today are gone, and never both.</summary>
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await ExecuteAsOwnerAsync(
            $"""
            INSERT INTO geo.holidays
            SELECT (jsonb_populate_record(one, jsonb_build_object('key', 'tonight', 'date', '{Tonight:yyyy-MM-dd}'))).*
            FROM geo.holidays AS one
            WHERE one.key IN ('labour-day', 'independence') AND extract(year FROM one.date) = {Tonight.Year}
            ORDER BY one.date LIMIT 1
            """
        );
    }

    protected override void Configure(IServiceCollection services)
    {
        base.Configure(services);
        services.AddSingleton<TimeProvider>(new Later(Ahead));
    }

    private static TimeSpan UntilTheNight(DateTimeOffset now) =>
        new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddDays(1).AddMinutes(90) - now;

    private sealed class Later(TimeSpan by) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + by;
    }
}
