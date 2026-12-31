using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

public sealed class HoursTests
{
    [Test]
    public async Task Day_KeepsItsShiftsInOrder_AndTheyMayTouch()
    {
        var day = Day("19:00-01:00", "09:00-13:00", "13:00-15:00");

        await Assert.That(string.Join(' ', day.Shifts)).IsEqualTo("09:00-13:00 13:00-15:00 19:00-01:00");
        await Assert.That(day.IsClosed || day.IsAllDay).IsFalse();
    }

    [Test]
    [Arguments("09:00-13:00", "12:59-15:00")]
    [Arguments("20:00-03:00", "22:00-23:00")]
    [Arguments("09:00-13:00", "09:00-13:00")]
    public async Task ShiftsThatOverlap_AreRefused_AndNamed(string one, string other)
    {
        var refused = DayHours.Create([Shift(other), Shift(one)]);

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.OverlapCode);
        await Assert.That(refused.Error.Message).Contains(one).And.Contains(other);
    }

    [Test]
    public async Task Day_HasFromOneToSixShifts()
    {
        Shift[] seven = [.. Enumerable.Range(9, 7).Select(hour => Shift($"{hour:00}:00-{hour:00}:30"))];

        await Assert.That(DayHours.Create([]).Error).IsEqualTo(TimetableErrors.NoShifts);
        await Assert.That(DayHours.Create(seven[..6]).Value.Shifts).Count().IsEqualTo(6);
        await Assert.That(DayHours.Create(seven).Error).IsEqualTo(TimetableErrors.TooManyShifts);
    }

    [Test]
    public async Task ClosedAndAllDay_AreWords()
    {
        await Assert.That((DayHours.Closed.IsClosed, DayHours.Closed.IsAllDay)).IsEqualTo((true, false));
        await Assert.That((DayHours.AllDay.IsClosed, DayHours.AllDay.IsAllDay)).IsEqualTo((false, true));
    }

    [Test]
    public async Task Week_SaysItsSevenDays()
    {
        var six = Week.Days.Skip(1).ToDictionary(day => day, _ => DayHours.Closed);

        await Assert.That(Week.Create(six).Error).IsEqualTo(TimetableErrors.DaysMissing);
        await Assert.That(EveryDay(DayHours.Closed).IsClosed).IsTrue();
        await Assert.That(Only(DayOfWeek.Friday, "09:00-10:00").Week.IsClosed).IsFalse();
    }

    [Test]
    [Arguments(-1, false)]
    [Arguments(0, true)]
    [Arguments(240, true)]
    [Arguments(241, false)]
    public async Task LastOrder_IsUpToFourHoursBefore(int minutes, bool isValid) =>
        await Assert.That(LastOrder.Create(minutes).IsSuccess).IsEqualTo(isValid);

    [Test]
    public async Task Zone_IsAnIanaName()
    {
        await Assert.That(LocalZone.Create("Mars/Olympus").Error).IsEqualTo(TimetableErrors.UnknownZone);
        await Assert.That(LocalZone.Create("Argentina Standard Time").Error).IsEqualTo(TimetableErrors.UnknownZone);
        await Assert.That(LocalZone.Create(null).IsFailure).IsTrue();
        await Assert.That(LocalZone.FromStorage(BuenosAires.Value)).IsEqualTo(BuenosAires);
        await Assert.That(BuenosAires.ToString()).IsEqualTo("America/Argentina/Buenos_Aires");
    }

    [Test]
    public async Task Period_EndsAfterItStarts_AndOnlyAClosureHasNoEnd()
    {
        var hours = HoursOf(Day("09:00-13:00"));
        var day = Date("2027-01-05");

        await Assert
            .That(Period.Create(PeriodId.New(), day, day.AddDays(-1), hours: null).Error)
            .IsEqualTo(TimetableErrors.PeriodOrder);
        await Assert
            .That(Period.Create(PeriodId.New(), day, lastDay: null, hours).Error)
            .IsEqualTo(TimetableErrors.PeriodWithNoEnd);
        await Assert.That(Period.Create(PeriodId.New(), day, day, hours).IsSuccess).IsTrue();
        await Assert.That(Period.Create(PeriodId.New(), day, lastDay: null, hours: null).IsSuccess).IsTrue();
    }

    [Test]
    public async Task Stop_IsOnItsDays()
    {
        var weekly = Stop.Weekly(
            DayOfWeek.Tuesday,
            Date("2027-01-05"),
            Date("2027-01-19"),
            Shift("12:00-15:00"),
            new HashSet<DateOnly> { Date("2027-01-12") }
        );
        var once = Stop.Once(Date("2027-01-06"), Shift("12:00-15:00"));
        var days = Enumerable.Range(1, 31).Select(day => new DateOnly(2027, 1, day)).ToArray();

        await Assert.That(string.Join(' ', days.Where(weekly.IsOn).Select(day => day.Day))).IsEqualTo("5 19");
        await Assert.That(string.Join(' ', days.Where(once.IsOn).Select(day => day.Day))).IsEqualTo("6");
    }

    [Test]
    public async Task Life_SaysTheState()
    {
        var now = At("2027-01-05 12:00");

        await Assert.That(new BranchLife(null, null, null).State).IsEqualTo(BranchState.InPreparation);
        await Assert.That(new BranchLife(now, null, null).State).IsEqualTo(BranchState.InService);
        await Assert.That(new BranchLife(now, null, now).State).IsEqualTo(BranchState.ClosedForGood);
    }

    /// <summary>Whoever sends the same again changes nothing, and what is compared is what it says.</summary>
    [Test]
    public async Task HoursThatSayTheSame_AreEqual()
    {
        await Assert.That(Usual()).IsEqualTo(Usual());
        await Assert.That(Usual().GetHashCode()).IsEqualTo(Usual().GetHashCode());
        await Assert.That(Usual() with { LastOrder = LastOrder.AtClosing }).IsNotEqualTo(Usual());
        await Assert.That(HoursOf(Day("09:00-13:00"), delivery: Day("19:00-23:30"))).IsNotEqualTo(Usual());
        await Assert.That(HoursOf(Day("09:00-13:01"), delivery: Day("19:00-23:00"))).IsNotEqualTo(Usual());
        await Assert.That(HoursOf(Day("09:00-13:00"))).IsNotEqualTo(Usual());
        await Assert.That(DayHours.AllDay).IsNotEqualTo(DayHours.Closed);

        static Hours Usual() => HoursOf(Day("09:00-13:00"), delivery: Day("19:00-23:00"));
    }

    [Test]
    public async Task DateAndStopThatSayTheSame_AreEqual()
    {
        await Assert
            .That(On("2027-01-05", Day("09:00-13:00"), DayHours.Closed))
            .IsEqualTo(On("2027-01-05", Day("09:00-13:00"), DayHours.Closed));
        await Assert
            .That(On("2027-01-05", Day("09:00-13:00")))
            .IsNotEqualTo(On("2027-01-05", Day("09:00-13:00"), DayHours.Closed));
        await Assert
            .That(Weekly(DayOfWeek.Tuesday, "12:00-15:00", "2027-01-05"))
            .IsEqualTo(Weekly(DayOfWeek.Tuesday, "12:00-15:00", "2027-01-05"));
        await Assert
            .That(Weekly(DayOfWeek.Tuesday, "12:00-15:00", "2027-01-05"))
            .IsNotEqualTo(Weekly(DayOfWeek.Tuesday, "12:00-15:00"));
    }

    [Test]
    [Arguments("2027-01-05", null, "Tuesday", true)]
    [Arguments("2027-01-05", "2027-01-05", "Tuesday", true)]
    [Arguments("2027-01-05", "2027-01-05", "Wednesday", false)]
    [Arguments("2027-01-05", "2027-01-10", "Monday", false)]
    [Arguments("2027-01-05", "2027-01-11", "Monday", true)]
    [Arguments("2027-01-05", "2027-01-04", "Tuesday", false)]
    public async Task Span_HasTheDaysThatAreInIt(string first, string? last, string weekday, bool has) =>
        await Assert
            .That(new DaySpan(Date(first), last is null ? null : Date(last)).Has(Enum.Parse<DayOfWeek>(weekday)))
            .IsEqualTo(has);
}
