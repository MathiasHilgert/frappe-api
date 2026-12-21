using Frappe.Geo.Domain.Holidays;
using Frappe.Geo.Domain.Holidays.Events;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using static Frappe.Geo.UnitTests.Holidays.HolidayFixtures;

namespace Frappe.Geo.UnitTests.Holidays;

public sealed class HolidayCalendarTests
{
    private static readonly DateOnly January = new(2027, 1, 10);
    private static readonly DateTimeOffset Checked = new(2027, 1, 10, 3, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task FirstEdition_AddsEveryHoliday_AndAnnouncesEachOne()
    {
        var calendar = HolidayCalendar.Open(Country, null, 2027);

        var result = calendar.Refresh(Edition(Draft("a", 3), Draft("b", 4)), new(2027, 12, 1), Checked);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(calendar.Id).IsEqualTo(new HolidayCalendarId("ZZ/2027"));
        await Assert.That(calendar.Place).IsEqualTo("ZZ");
        await Assert.That(calendar.Year).IsEqualTo(2027);
        await Assert.That(calendar.Status).IsEqualTo(CalendarStatus.Official);
        await Assert.That(calendar.Source).IsEqualTo("file");
        await Assert.That(calendar.SourceVersion).IsEqualTo("v1");
        await Assert.That(calendar.CheckedAt).IsEqualTo(Checked);
        await Assert.That(calendar.Holidays.Count).IsEqualTo(2);
        await Assert
            .That(calendar.DomainEvents.OfType<HolidayAdded>().Select(added => added.Key))
            .IsEquivalentTo(["a", "b"]);
        await Assert.That(calendar.DomainEvents.OfType<HolidayAdded>().All(added => added.IsOfficial)).IsTrue();
    }

    [Test]
    public async Task SameEdition_ChangesNothing_AndAnnouncesNothing()
    {
        var calendar = Loaded(Draft("a", 3), Draft("b", 4));

        Taken(
            calendar.Refresh(Edition(Draft("a", 3), Draft("b", 4) with { Name = Text("renamed") }), January, Checked)
        );

        await Assert.That(calendar.DomainEvents).IsEmpty();
        await Assert
            .That(calendar.Holidays.Single(holiday => string.Equals(holiday.Key, "b", StringComparison.Ordinal)).Name)
            .IsEqualTo(Text("renamed"));
    }

    [Test]
    public async Task RetiredCalendar_AnnouncesWhatItLoses_AndComesBackWithItsNextEdition()
    {
        var calendar = Loaded(Draft("a", 3), Draft("b", 4), Draft("c", 5));

        Taken(calendar.Retire(January, Checked));

        await Assert.That(calendar.IsRetired).IsTrue();
        await Assert.That(calendar.Holidays).IsEmpty();
        await Assert.That(calendar.SourceVersion).IsNull();
        await Assert.That(calendar.DomainEvents.OfType<HolidayRemoved>().Count()).IsEqualTo(3);

        Taken(calendar.Refresh(Edition(Draft("a", 3)), January, Checked));

        await Assert.That(calendar.IsRetired).IsFalse();
        await Assert.That(calendar.Holidays.Count).IsEqualTo(1);
    }

    [Test]
    public async Task CalendarWithNoHolidays_IsRetired_AndAnnouncesNothing()
    {
        var calendar = HolidayCalendar.Open(Country, null, 2027);

        Taken(calendar.Retire(January, Checked));

        await Assert.That(calendar.IsRetired).IsTrue();
        await Assert.That(calendar.DomainEvents).IsEmpty();
    }

    [Test]
    public async Task HolidayOnAnotherDay_IsMoved_UnderItsKey()
    {
        var calendar = Loaded(Draft("a", 3));

        Taken(calendar.Refresh(Edition(Draft("a", 5)), January, Checked));

        var moved = calendar.DomainEvents.OfType<HolidayMoved>().Single();
        await Assert.That(moved.Date).IsEqualTo(new DateOnly(2027, 3, 5));
        await Assert.That(moved.PreviousDate).IsEqualTo(new DateOnly(2027, 3, 3));
        await Assert.That(calendar.Holidays.Single().Date).IsEqualTo(new DateOnly(2027, 3, 5));
    }

    [Test]
    public async Task HolidayThatLeaves_IsRemoved_AndAnnounced()
    {
        var calendar = Loaded(Draft("a", 3), Draft("b", 4));

        Taken(calendar.Refresh(Edition(Draft("a", 3)), January, Checked));

        var removed = calendar.DomainEvents.OfType<HolidayRemoved>().Single();
        await Assert.That(removed.Key).IsEqualTo("b");
        await Assert.That(removed.PreviousDate).IsEqualTo(new DateOnly(2027, 3, 4));
        await Assert.That(calendar.Holidays.Select(holiday => holiday.Key)).IsEquivalentTo(["a"]);
    }

    [Test]
    public async Task ProvisionalHoliday_IsAnnouncedAsNotOfficial()
    {
        var calendar = HolidayCalendar.Open(Country, null, 2027);

        Taken(
            calendar.Refresh(
                Edition(Draft("a", 3) with { IsProvisional = true }) with
                {
                    Status = CalendarStatus.Provisional,
                },
                January,
                Checked
            )
        );
        Taken(calendar.Refresh(Edition(Draft("b", 3)), January, Checked));

        await Assert.That(calendar.DomainEvents.OfType<HolidayAdded>().First().IsOfficial).IsFalse();
        await Assert.That(calendar.DomainEvents.OfType<HolidayAdded>().Last().IsOfficial).IsTrue();
        // What left was never official, whatever replaces it.
        await Assert.That(calendar.DomainEvents.OfType<HolidayRemoved>().Single().IsOfficial).IsFalse();
    }

    [Test]
    [Arguments(1, 3, 3, "a day already past")]
    [Arguments(3, 3, 1, "a day already past")]
    public async Task ChangeOfADayAlreadyPast_ChangesNothing(int fromMonth, int toMonth, int newMonth, string reason)
    {
        var calendar = Loaded(Draft("a", 3, month: fromMonth));

        var result = calendar.Refresh(
            Edition(Draft("a", 4, month: newMonth), Draft("b", 9, month: toMonth)),
            new(2027, 2, 1),
            Checked.AddDays(1)
        );

        await Assert.That(result.Error.Code).IsEqualTo(HolidayErrors.SuspiciousChangeCode);
        await Assert.That(result.Error.Message).Contains(reason);
        await Assert.That(calendar.DomainEvents).IsEmpty();
        await Assert.That(calendar.CheckedAt).IsEqualTo(Checked);
        await Assert.That(calendar.Holidays.Single().Date).IsEqualTo(new DateOnly(2027, fromMonth, 3));
    }

    [Test]
    public async Task HolidayAlreadyPast_ThatWouldBeOfAnotherCategory_ChangesNothing_ButOneStillToComeIsTaken()
    {
        var past = Loaded(Draft("a", 3, month: 1), Draft("b", 9, month: 6));
        var coming = Loaded(Draft("a", 3, month: 1), Draft("b", 9, month: 6));
        var today = new DateOnly(2027, 2, 1);

        // The category says whether the day was off: a day people already worked, or did not, is not rewritten.
        var refused = past.Refresh(
            Edition(Draft("a", 3, month: 1) with { Category = "no_laborable" }, Draft("b", 9, month: 6)),
            today,
            Checked
        );
        var taken = coming.Refresh(
            Edition(Draft("a", 3, month: 1), Draft("b", 9, month: 6) with { Category = "no_laborable" }),
            today,
            Checked
        );

        await Assert.That(refused.Error.Code).IsEqualTo(HolidayErrors.SuspiciousChangeCode);
        await Assert.That(refused.Error.Message).Contains("a day already past");
        await Assert.That(past.Holidays.Select(holiday => holiday.Category)).IsEquivalentTo(["holiday", "holiday"]);
        await Assert.That(taken.IsSuccess).IsTrue();
        await Assert
            .That(coming.Holidays.Select(holiday => holiday.Category))
            .IsEquivalentTo(["holiday", "no_laborable"]);
    }

    [Test]
    public async Task NewHolidayOnADayAlreadyPast_ChangesNothing()
    {
        var calendar = Loaded(Draft("a", 3, month: 6));

        var result = calendar.Refresh(
            Edition(Draft("a", 3, month: 6), Draft("b", 1, month: 1)),
            new(2027, 2, 1),
            Checked
        );

        await Assert.That(result.IsFailure).IsTrue();
        await Assert.That(calendar.Holidays.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ThreeFutureHolidaysGoneAtOnce_ChangeNothing_ButTwoDo()
    {
        var three = Loaded(Draft("a", 3), Draft("b", 4), Draft("c", 5), Draft("d", 6));
        var two = Loaded(Draft("a", 3), Draft("b", 4), Draft("c", 5), Draft("d", 6));

        var refused = three.Refresh(Edition(Draft("a", 3)), January, Checked);
        var taken = two.Refresh(Edition(Draft("a", 3), Draft("b", 4)), January, Checked);

        await Assert.That(refused.Error.Message).Contains("3 future holidays");
        await Assert.That(refused.Error.Message).Contains("v1");
        await Assert.That(three.Holidays.Count).IsEqualTo(4);
        await Assert.That(taken.IsSuccess).IsTrue();
        await Assert.That(two.Holidays.Count).IsEqualTo(2);
    }

    [Test]
    public async Task AcceptedEdition_IsTakenHoweverMuchItChanges()
    {
        var calendar = Loaded(Draft("a", 3), Draft("b", 4), Draft("c", 5), Draft("d", 6, month: 1));

        var result = calendar.Refresh(Edition(Draft("a", 3)) with { IsAccepted = true }, new(2027, 2, 1), Checked);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(calendar.Holidays.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ReviewedFilesOfTheRepository_AreTaken_HoweverMuchTheyChange()
    {
        var calendar = Loaded(Draft("a", 3), Draft("b", 4), Draft("c", 5), Draft("d", 6, month: 1));

        var result = calendar.Refresh(
            Edition(Draft("a", 9, month: 1)) with
            {
                SourceVersion = null,
            },
            new(2027, 2, 1),
            Checked
        );

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(calendar.Holidays.Single().Date).IsEqualTo(new DateOnly(2027, 1, 9));
    }

    [Test]
    public async Task OfficialHolidayThatLeaves_IsAnnouncedAsOfficial()
    {
        var calendar = Loaded(Draft("a", 3), Draft("b", 4));

        Taken(calendar.Refresh(Edition(Draft("a", 3)) with { Status = CalendarStatus.Provisional }, January, Checked));

        await Assert.That(calendar.DomainEvents.OfType<HolidayRemoved>().Single().IsOfficial).IsTrue();
    }

    [Test]
    public async Task Calendar_RemembersWhenItsSourceLastAnswered()
    {
        var calendar = HolidayCalendar.Open(Country, null, 2027);

        await Assert.That(calendar.SourceAnsweredAt).IsNull();
        calendar.SourceAnswered(Checked);

        await Assert.That(calendar.SourceAnsweredAt).IsEqualTo(Checked);
        await Assert
            .That(HolidayErrors.SourceSilent(calendar.Id, Checked).Message)
            .IsEqualTo("The official source of the calendar ZZ/2027 has not answered since 2027-01-10 03:00Z.");
    }

    [Test]
    [Arguments("ZZ/2027")]
    [Arguments("ZZ-1/2027")]
    public async Task RefusalWithAVersion_SaysWhereToAcceptIt(string calendar)
    {
        var error = HolidayErrors.SuspiciousChange(new(calendar), "because.", "abc");

        await Assert
            .That(error.Message)
            .EndsWith("""To accept it, add { "year": 2027, "version": "abc" } to "accepted" in holidays/ZZ.json.""");
    }

    [Test]
    public async Task RefusalWithNoVersion_SaysOnlyWhy()
    {
        var error = HolidayErrors.SuspiciousChange(new("ZZ/2027"), "because.", version: null);

        await Assert.That(error.Message).IsEqualTo("The calendar ZZ/2027 was kept as it was: because.");
        await Assert.That(error.Kind).IsEqualTo(ErrorKind.Conflict);
    }

    [Test]
    public async Task CalendarOfADivision_IsNamedByIt()
    {
        var calendar = HolidayCalendar.Open(Country, new("ZZ-1"), 2027);

        await Assert.That(calendar.Id).IsEqualTo(new HolidayCalendarId("ZZ-1/2027"));
        await Assert.That(calendar.Place).IsEqualTo("ZZ-1");
        await Assert.That(calendar.Division).IsEqualTo(new("ZZ-1"));
    }

    private static HolidayCalendar Loaded(params HolidayDraft[] drafts)
    {
        var calendar = HolidayCalendar.Open(Country, null, 2027);
        Taken(calendar.Refresh(Edition(drafts), January, Checked));
        ((IAggregateRoot)calendar).ClearDomainEvents();
        return calendar;
    }

    private static void Taken(Result result)
    {
        if (result.IsFailure)
            throw new InvalidOperationException(result.Error.Message);
    }

    private static CalendarEdition Edition(params HolidayDraft[] drafts) =>
        new(CalendarStatus.Official, "file", "v1", drafts, IsAccepted: false);

    private static HolidayDraft Draft(string key, int day, int month = 3) =>
        new(key, new DateOnly(2027, month, day), null, Text(key), "holiday", null, null, IsProvisional: false);
}
