using System.Globalization;
using Frappe.Businesses.Application.Mails;

namespace Frappe.Businesses.UnitTests.Mails;

/// <summary>
/// A business has no place, and nobody knows where whoever reads a mail is. The day it says is never after the one in
/// which it expires for them: in Argentina it is that very day or the one before.
/// </summary>
public sealed class LastSafeDayTests
{
    [Test]
    [Arguments("2027-01-07T02:10:00Z", "2027-01-06", "2027-01-06")]
    [Arguments("2027-01-07T11:59:59Z", "2027-01-06", "2027-01-07")]
    [Arguments("2027-01-07T12:00:00Z", "2027-01-07", "2027-01-07")]
    [Arguments("2027-01-30T05:17:00Z", "2027-01-29", "2027-01-30")]
    public async Task DayThatAMailSays_IsNeverAfterTheOneInWhichItExpires(string at, string said, string inArgentina)
    {
        var expiresAt = DateTimeOffset.Parse(at, CultureInfo.InvariantCulture);

        var day = LastSafeDay.Of(expiresAt);

        await Assert.That(day).IsEqualTo(DateOnly.Parse(said, CultureInfo.InvariantCulture));
        await Assert.That(DayAt(expiresAt, -3)).IsEqualTo(DateOnly.Parse(inArgentina, CultureInfo.InvariantCulture));
        await Assert
            .That(Enumerable.Range(-12, 27).Select(hours => DayAt(expiresAt, hours)))
            .ContainsOnly(there => there >= day);
    }

    private static DateOnly DayAt(DateTimeOffset instant, int hours) =>
        DateOnly.FromDateTime(instant.ToOffset(TimeSpan.FromHours(hours)).DateTime);
}
