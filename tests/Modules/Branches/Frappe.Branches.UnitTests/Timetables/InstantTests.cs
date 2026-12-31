using Frappe.Branches.Domain.Timetables;
using Frappe.Branches.Presentation.Schedules;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>
/// An instant as a client writes it. One with no offset could be of any clock, so nobody guesses which.
/// </summary>
public sealed class InstantTests
{
    [Test]
    [Arguments("2026-12-29T17:00-03:00")]
    [Arguments("2026-12-29T17:00:00-03:00")]
    [Arguments("2026-12-29T17:00:00.000-03:00")]
    [Arguments("2026-12-29T17:00:00.00000001-03:00")]
    [Arguments("2026-12-29T17:00:00.000000000-03:00")]
    [Arguments("2026-12-29T20:00:00Z")]
    [Arguments("2026-12-29t20:00:00z")]
    [Arguments("2026-12-29T20:00Z")]
    [Arguments("2026-12-30T01:45:00+05:45")]
    public async Task Instant_IsReadWithItsOffset(string text) =>
        await Assert
            .That(Instant.Create(text).Value.Value)
            .IsEqualTo(new DateTimeOffset(2026, 12, 29, 20, 0, 0, TimeSpan.Zero));

    /// <summary>What others are told of it is then what is kept.</summary>
    [Test]
    [Arguments("2026-12-29T17:00:00.123456-03:00")]
    [Arguments("2026-12-29T17:00:00.1234567-03:00")]
    [Arguments("2026-12-29T17:00:00.123456999-03:00")]
    public async Task Instant_IsReadToTheMicrosecond(string text) =>
        await Assert
            .That(Instant.Create(text).Value.Value)
            .IsEqualTo(new DateTimeOffset(2026, 12, 29, 20, 0, 0, TimeSpan.Zero).AddMicroseconds(123_456));

    [Test]
    [Arguments("2026-12-29T17:00:00")]
    [Arguments("2026-12-29T17:00")]
    [Arguments("2026-12-29T17:00:00.000")]
    [Arguments("2026-12-29")]
    [Arguments("17:00")]
    [Arguments("2026-12-29T17:00:00.-03:00")]
    [Arguments("2026-12-29T17:00:00.00000000")]
    [Arguments("0001-01-01T00:00:00+14:00")]
    [Arguments("")]
    public async Task InstantOfNoClock_IsRefused(string text) =>
        await Assert.That(Instant.Create(text).Error).IsEqualTo(TimetableErrors.InstantInvalid);
}
