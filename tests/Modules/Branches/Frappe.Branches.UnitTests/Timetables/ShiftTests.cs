using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

public sealed class ShiftTests
{
    [Test]
    [Arguments("09:00-13:00", 540, 780)]
    [Arguments("20:00-03:00", 1200, 1620)]
    [Arguments("20:00-00:00", 1200, 1440)]
    [Arguments("00:00-03:15", 0, 195)]
    public async Task Shift_BelongsToTheDayItStarts(string text, int start, int end)
    {
        await Assert.That((Shift(text).StartMinute, Shift(text).EndMinute)).IsEqualTo((start, end));
        await Assert.That(Shift(text).ToString()).IsEqualTo(text);
    }

    [Test]
    public async Task ShiftWithNoLength_IsRefused() =>
        await Assert
            .That(Domain.Timetables.Shift.Create(new(9, 0), new(9, 0)).Error)
            .IsEqualTo(TimetableErrors.NoLength);

    [Test]
    public async Task ShiftWithSeconds_IsRefused()
    {
        await Assert
            .That(Domain.Timetables.Shift.Create(new(9, 0, 1), new(10, 0)).Error)
            .IsEqualTo(TimetableErrors.NotWholeMinutes);
        await Assert
            .That(Domain.Timetables.Shift.Create(new(9, 0), new(10, 0, 0, 1)).Error)
            .IsEqualTo(TimetableErrors.NotWholeMinutes);
    }

    [Test]
    [Arguments("20:00-05:00", "05:00", true)]
    [Arguments("20:00-05:01", "05:00", false)]
    [Arguments("05:00-09:00", "05:00", true)]
    [Arguments("04:59-09:00", "05:00", false)]
    [Arguments("20:00-00:00", "00:00", true)]
    [Arguments("00:00-09:00", "00:00", true)]
    [Arguments("20:00-00:01", "00:00", false)]
    [Arguments("20:00-06:30", "06:30", true)]
    [Arguments("20:00-06:30", "06:29", false)]
    [Arguments("06:29-10:00", "06:30", false)]
    public async Task Shift_FitsInADayOfWork_ThatGoesFromItsEndToTheNext(string text, string dayEnd, bool fits) =>
        await Assert.That(Shift(text).FitsIn(EndsAt(dayEnd))).IsEqualTo(fits);

    /// <summary>
    /// Each hour is written in one way: the midnight that ends a day is <c>00:00</c>, of the next one.
    /// </summary>
    [Test]
    [Arguments("00:00", true)]
    [Arguments("23:59", true)]
    [Arguments("24:00", false)]
    [Arguments("9:00", false)]
    [Arguments("09:00:00", false)]
    [Arguments(" 09:00", false)]
    [Arguments("٠٩:٠٠", false)]
    [Arguments("", false)]
    [Arguments(null, false)]
    public async Task Hour_IsWrittenInOneWay(string? written, bool isOne) =>
        await Assert.That(Hour.Create(written).IsSuccess).IsEqualTo(isOne);
}
