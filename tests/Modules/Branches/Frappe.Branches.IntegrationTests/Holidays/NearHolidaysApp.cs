namespace Frappe.Branches.IntegrationTests.Holidays;

/// <summary>
/// The same calendars with a holiday of the country, one of Salta and one of Mendoza in the next days, the last on the
/// day of the first, whatever day of the year the tests run.
/// </summary>
public sealed class NearHolidaysApp : HolidaysApp
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime);

    public DateOnly OfTheCountry { get; } = Today.AddDays(5);

    public DateOnly OfSalta { get; } = Today.AddDays(6);

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await AddAsync("near-country", "labour-day", OfTheCountry);
        await AddAsync("near-salta", "battle-of-salta", OfSalta);
        await AddAsync("near-mendoza", "saint-james-mendoza", OfTheCountry);
    }

    /// <summary>One like another of its calendar, on its own day.</summary>
    private Task AddAsync(string key, string like, DateOnly day) =>
        ExecuteAsOwnerAsync(
            $"""
            INSERT INTO geo.holidays
            SELECT (jsonb_populate_record(one, jsonb_build_object('key', '{key}', 'date', '{day:yyyy-MM-dd}'))).*
            FROM geo.holidays AS one WHERE one.key = '{like}' AND extract(year FROM one.date) = {day.Year}
            """
        );
}
