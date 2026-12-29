using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

public sealed class ScheduleTests
{
    [Test]
    public async Task NewSchedule_IsInTheZoneOfItsCity_FromTheDayItIsThere()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, Utc("2027-01-05 02:00"));

        await Assert
            .That(schedule.Rules.Single())
            .IsEqualTo(new DayRule(Date("2027-01-04"), BuenosAires, Time("05:00")));
    }

    /// <summary>Created at two in the morning and moved at once: the night that is not over yet goes on being of its first city.</summary>
    [Test]
    public async Task BranchCreatedAndMovedInTheSameNight_KeepsTheZoneOfThatNight()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-05 02:00"));

        schedule.MoveTo(NewYork, isInService: true, At("2027-01-05 02:10"));

        await Assert
            .That(
                schedule.Rules.SequenceEqual([
                    new(Date("2027-01-04"), BuenosAires, Time("05:00")),
                    new(Date("2027-01-05"), NewYork, Time("05:00")),
                ])
            )
            .IsTrue();
    }

    [Test]
    public async Task BranchThatNeverWorked_ChangesItsZoneWithNothingBehind()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

        schedule.StartIn(NewYork);

        await Assert.That(schedule.Rules.Single()).IsEqualTo(new DayRule(Date("2027-01-04"), NewYork, Time("05:00")));
        await Assert.That(schedule.Zone).IsEqualTo(NewYork);
    }

    /// <summary>At two in the morning it is still the day before, so the next day of work is today.</summary>
    [Test]
    [Arguments("2027-02-10 12:00", "2027-02-11")]
    [Arguments("2027-02-10 02:00", "2027-02-10")]
    public async Task BranchThatMoves_IsInTheOtherZoneFromTheNextDayOfWork(string now, string from)
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

        schedule.MoveTo(NewYork, isInService: true, At(now));

        await Assert
            .That(
                schedule.Rules.SequenceEqual([
                    new(Date("2027-01-04"), BuenosAires, Time("05:00")),
                    new(Date(from), NewYork, Time("05:00")),
                ])
            )
            .IsTrue();
    }

    [Test]
    public async Task SecondMoveOfTheSameDay_TakesThePlaceOfTheFirst_AndTheSameZoneIsNoMove()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var cordoba = LocalZone.Create("America/Argentina/Cordoba").Value;

        schedule.MoveTo(BuenosAires, isInService: true, At("2027-02-10 12:00"));
        await Assert.That(schedule.Rules).Count().IsEqualTo(1);

        schedule.MoveTo(NewYork, isInService: true, At("2027-02-10 12:00"));
        schedule.MoveTo(cordoba, isInService: true, At("2027-02-10 13:00"));

        await Assert.That(schedule.Rules).Count().IsEqualTo(2);
        await Assert.That(schedule.Rules[^1]).IsEqualTo(new DayRule(Date("2027-02-11"), cordoba, Time("05:00")));
    }

    [Test]
    [Arguments("00:00", true)]
    [Arguments("12:00", true)]
    [Arguments("12:01", false)]
    [Arguments("20:00", false)]
    public async Task DayOfWork_EndsAtNoonAtTheLatest(string end, bool isTaken)
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

        var result = schedule.EndDayAt(Time(end), hasStops: false, isInService: true, At("2027-02-10 12:00"));

        await Assert.That(result.IsSuccess).IsEqualTo(isTaken);
        if (!isTaken)
            await Assert.That(result.Error.Code).IsEqualTo(TimetableErrors.DayEndTooLateCode);
    }

    /// <summary>What is being sold tonight is of the day it was going to be of.</summary>
    [Test]
    public async Task AnotherEndOfTheDay_CountsFromTheNextOne_AndMayBeTakenBack()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

        Must(schedule.EndDayAt(Time("07:00"), hasStops: false, isInService: true, At("2027-02-10 23:00")));
        await Assert
            .That(
                schedule.Rules.SequenceEqual([
                    new(Date("2027-01-04"), BuenosAires, Time("05:00")),
                    new(Date("2027-02-11"), BuenosAires, Time("07:00")),
                ])
            )
            .IsTrue();
        await Assert.That(schedule.Events()).Count().IsEqualTo(1);

        Must(schedule.EndDayAt(Time("05:00"), hasStops: false, isInService: true, At("2027-02-10 23:30")));
        await Assert.That(schedule.Rules).Count().IsEqualTo(1);
    }

    [Test]
    public async Task EndOfTheDayAndZone_ChangeTogether_OnTheSameDay()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

        Must(schedule.EndDayAt(Time("07:00"), hasStops: false, isInService: true, At("2027-02-10 12:00")));
        schedule.MoveTo(NewYork, isInService: true, At("2027-02-10 13:00"));
        Must(schedule.EndDayAt(Time("06:00"), hasStops: false, isInService: true, At("2027-02-10 14:00")));

        await Assert.That(schedule.Rules).Count().IsEqualTo(2);
        await Assert.That(schedule.Rules[^1]).IsEqualTo(new DayRule(Date("2027-02-11"), NewYork, Time("06:00")));
    }

    [Test]
    public async Task EndOfTheDay_ThatCutsAShift_IsRefused_AndChangesNothing()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        Must(
            schedule.Plan(
                HoursOf(Day("20:00-04:00")),
                hasStops: false,
                isInService: false,
                EveryService,
                At("2027-01-04 12:00")
            )
        );

        var refused = schedule.EndDayAt(Time("03:00"), hasStops: false, isInService: true, At("2027-02-10 12:00"));

        await Assert.That(refused.Error.Code).IsEqualTo(TimetableErrors.DayEndCrossesCode);
        await Assert.That(schedule.Rules).Count().IsEqualTo(1);
    }

    [Test]
    public async Task SameHoursAgain_ChangeNothing_AndNobodyIsTold()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

        Must(
            schedule.Plan(
                HoursOf(Day("09:00-13:00")),
                hasStops: false,
                isInService: true,
                EveryService,
                At("2027-01-04 12:00")
            )
        );
        Must(
            schedule.Plan(
                HoursOf(Day("09:00-13:00")),
                hasStops: false,
                isInService: true,
                EveryService,
                At("2027-01-04 12:00")
            )
        );

        await Assert.That(schedule.Hours).IsEqualTo(HoursOf(Day("09:00-13:00")));
        await Assert.That(schedule.Events()).Count().IsEqualTo(1);
    }

    /// <summary>Delivery alone is enough: it is open on some day.</summary>
    [Test]
    public async Task BranchInService_KeepsHoursOnSomeDay()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));
        var closed = HoursOf(DayHours.Closed);

        var refused = schedule.Plan(closed, hasStops: false, isInService: true, EveryService, At("2027-01-04 12:00"));

        await Assert.That(refused.Error).IsEqualTo(BranchErrors.RequiredInService);
        Must(schedule.Plan(closed, hasStops: false, isInService: false, EveryService, At("2027-01-04 12:00")));
        await Assert.That(schedule.OpensFor(EveryService, Date("2027-01-04"))).IsFalse();
        Must(
            schedule.Plan(
                HoursOf(DayHours.Closed, delivery: Day("19:00-23:00")),
                hasStops: false,
                isInService: true,
                EveryService,
                At("2027-01-04 12:00")
            )
        );
        await Assert.That(schedule.OpensFor(EveryService, Date("2027-01-04"))).IsTrue();
    }

    [Test]
    public async Task FoodTruck_HasNoHours()
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2027-01-04 12:00"));

        var refused = schedule.Plan(
            HoursOf(Day("09:00-13:00")),
            hasStops: true,
            isInService: false,
            EveryService,
            At("2027-01-04 12:00")
        );

        await Assert.That(refused.Error).IsEqualTo(TimetableErrors.OnlyStops);
    }

    /// <summary>Hours of a way of serving that it does not offer open nothing.</summary>
    [Test]
    public async Task HoursOfWhatIsNotOffered_AreNoHours()
    {
        var hours = HoursOf(DayHours.Closed, delivery: Day("19:00-23:00"));

        await Assert.That(hours.OpensFor([Service.EatIn])).IsFalse();
        await Assert.That(hours.OpensFor([Service.EatIn, Service.Delivery])).IsTrue();
        await Assert.That(hours.OpensFor([])).IsTrue();
        await Assert.That(HoursOf(Day("09:00-13:00")).OpensFor([Service.Pickup])).IsTrue();
    }

    /// <summary>Of one in preparation only its owners know. From the day it works on, what is told is always all of it.</summary>
    [Test]
    public async Task ScheduleOfABranchThatWorks_IsToldWhole_AndNobodyHearsOfOneInPreparation()
    {
        var now = At("2027-01-04 12:00");
        var hours = HoursOf(Day("09:00-13:00"));
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, now);
        Must(schedule.Plan(hours, hasStops: false, isInService: false, EveryService, now));
        Must(schedule.EndDayAt(Time("06:00"), hasStops: false, isInService: false, now));
        await Assert.That(schedule.Events()).IsEmpty();

        schedule.Launch(now);

        var told = schedule.Events().OfType<ScheduleChanged>().Single();
        await Assert.That((told.BranchId, told.ChangedAt, told.Schedule.Hours)).IsEqualTo((schedule.Id, now, hours));
        await Assert.That(told.Schedule.Rules.SequenceEqual(schedule.Rules)).IsTrue();
    }

    /// <summary>It was closed on Christmas, whatever it does from the 28th on.</summary>
    [Test]
    [Arguments("2026-12-31", true, "closed 2026-12-20 2026-12-27, open 2026-12-28 2026-12-31")]
    [Arguments("2027-01-05", false, "closed 2026-12-20 2027-01-05")]
    [Arguments("2026-12-31", true, "open 2026-12-20 2026-12-31", "2026-12-20 12:00")]
    [Arguments("2026-12-31", true, "open 2026-12-20 2026-12-31", "2026-12-15 12:00")]
    public async Task PeriodThatBegan_ChangesFromTodayOn(
        string last,
        bool opens,
        string expected,
        string now = "2026-12-28 12:00"
    )
    {
        var schedule = Schedule.Of(BranchId.New(), BuenosAires, At("2026-12-01 12:00"));
        Must(
            schedule.Plan(
                HoursOf(Day("09:00-23:00")),
                hasStops: false,
                isInService: true,
                EveryService,
                At("2026-12-01 12:00")
            )
        );
        var closed = ClosedFrom("2026-12-20", "2026-12-31");
        Must(
            schedule.Load(closed, Loading.LeavesWhatThereIs, hasStops: false, isInService: true, At("2026-12-10 12:00"))
        );
        var said = Period
            .Create(closed.Id, closed.FirstDay, Date(last), opens ? HoursOf(Day("10:00-14:00")) : null)
            .Value;

        Must(schedule.Load(said, Loading.LeavesWhatThereIs, hasStops: false, isInService: true, At(now)));

        await Assert
            .That(
                string.Join(
                    ", ",
                    schedule.Periods.Select(one =>
                        $"{(one.Hours is null ? "closed" : "open")} {one.FirstDay:yyyy-MM-dd} {one.LastDay:yyyy-MM-dd}"
                    )
                )
            )
            .IsEqualTo(expected);
        await Assert.That(schedule.Periods[^1].Id).IsEqualTo(closed.Id);
    }

    /// <summary>What is loaded for several branches is a part of each: one that two of them shared would be kept by one alone.</summary>
    [Test]
    public async Task WhatIsLoadedForSeveral_IsOfEachOne()
    {
        var now = At("2027-01-04 12:00");
        var date = ClosedOn("2027-02-01");
        var period = ClosedFrom("2027-03-01", "2027-03-05");
        var (one, other) = (
            Schedule.Of(BranchId.New(), BuenosAires, now),
            Schedule.Of(BranchId.New(), BuenosAires, now)
        );

        foreach (var schedule in new[] { one, other })
        {
            Must(schedule.Load(date, Loading.LeavesWhatThereIs, hasStops: false, isInService: true, now));
            Must(schedule.Load(period, Loading.LeavesWhatThereIs, hasStops: false, isInService: true, now));
        }

        await Assert.That(one.Dates.Single()).IsEqualTo(other.Dates.Single());
        await Assert.That(ReferenceEquals(one.Dates.Single(), other.Dates.Single())).IsFalse();
        await Assert.That(ReferenceEquals(one.Periods.Single(), other.Periods.Single())).IsFalse();
    }
}
