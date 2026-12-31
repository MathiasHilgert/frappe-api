using Frappe.Branches.Domain.Attention;
using Frappe.Branches.Domain.Attention.Events;
using Frappe.Branches.Domain.Branches;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Attention;

/// <summary>What an owner is told that a branch needs, and how often. 10 February 2027 is a Wednesday.</summary>
public sealed class BranchAttentionTests
{
    private static readonly DateTimeOffset Noon = At("2027-02-10 12:00");
    private static readonly AttentionReason[] Nothing = [];

    [Test]
    [Arguments("NoContact")]
    [Arguments("NoStopsAhead")]
    [Arguments("LongInPreparation")]
    public async Task WhatABranchNeeds_IsToldOnce(string what)
    {
        var reason = Enum.Parse<AttentionReason>(what);
        var attention = BranchAttention.Of(BranchId.New());

        attention.Look([reason], Noon);
        attention.Look([reason], Noon.AddHours(1));
        attention.Look([reason], Noon.AddDays(400));

        await Assert.That(Told(attention)).IsEqualTo($"{reason}");
    }

    /// <summary>It was put right, and later it happened again: that is news.</summary>
    [Test]
    public async Task WhatHappensAgain_IsToldAgain()
    {
        var attention = BranchAttention.Of(BranchId.New());

        attention.Look([AttentionReason.NoStopsAhead], Noon);
        attention.Look(Nothing, Noon.AddDays(1));
        attention.Look([AttentionReason.NoStopsAhead], Noon.AddDays(8));

        await Assert.That(Told(attention)).IsEqualTo("NoStopsAhead NoStopsAhead");
    }

    /// <summary>Thirty days in preparation are told once in a life, whatever happens between.</summary>
    [Test]
    public async Task LongPreparation_IsToldOnceForever()
    {
        var attention = BranchAttention.Of(BranchId.New());

        attention.Look([AttentionReason.LongInPreparation], Noon);
        attention.Look(Nothing, Noon.AddDays(1));
        attention.Look([AttentionReason.LongInPreparation], Noon.AddDays(60));

        await Assert.That(Told(attention)).IsEqualTo("LongInPreparation");
    }

    /// <summary>A closure that nobody knows when ends is easy to forget: it is told every thirty days.</summary>
    [Test]
    public async Task ClosureWithNoEnd_IsToldEveryThirtyDays()
    {
        var attention = BranchAttention.Of(BranchId.New());

        foreach (var hours in new[] { 0, 1, (30 * 24) - 1, 30 * 24, 31 * 24, 60 * 24 })
            attention.Look([AttentionReason.ClosedWithoutEnd], Noon.AddHours(hours));

        await Assert.That(Told(attention)).IsEqualTo("ClosedWithoutEnd ClosedWithoutEnd ClosedWithoutEnd");
    }

    [Test]
    [Arguments("in service", true, "")]
    [Arguments("in service", false, "NoContact")]
    [Arguments("new", false, "")]
    [Arguments("30 days in preparation", false, "LongInPreparation")]
    [Arguments("closed and reopened", true, "")]
    [Arguments("closed for good", false, "")]
    [Arguments("last day passed", false, "")]
    public async Task Branch_NeedsWhatItsStateSays(string what, bool isReached, string expected)
    {
        var (life, createdAt, hasWorked) = what switch
        {
            "new" => (new BranchLife(null, null, null), Noon.AddDays(-29), false),
            "30 days in preparation" => (new BranchLife(null, null, null), Noon.AddDays(-30), false),
            "closed and reopened" => (new BranchLife(null, null, null), Noon.AddDays(-300), true),
            "closed for good" => (new BranchLife(Noon.AddDays(-90), null, Noon.AddDays(-1)), Noon.AddDays(-300), true),
            "last day passed" => (
                new BranchLife(Noon.AddDays(-90), Date("2027-02-09"), null),
                Noon.AddDays(-300),
                true
            ),
            _ => (new BranchLife(Noon.AddDays(-90), null, null), Noon.AddDays(-300), true),
        };

        var needs = AttentionReasons.Of(life, hasWorked, createdAt, isReached, hasStopsAhead: true, Palermo, Noon);

        await Assert.That(string.Join(' ', needs)).IsEqualTo(expected);
    }

    [Test]
    public async Task FoodTruckWithNoStopsAhead_NeedsOne()
    {
        var life = TimetableBuilder.InService;

        var needs = AttentionReasons.Of(
            life,
            true,
            Noon,
            true,
            hasStopsAhead: false,
            FoodTruck with
            {
                Stops = [],
            },
            Noon
        );
        var hasSome = AttentionReasons.Of(life, true, Noon, true, hasStopsAhead: true, FoodTruck, Noon);
        var isNoTruck = AttentionReasons.Of(life, true, Noon, true, hasStopsAhead: false, Palermo, Noon);

        await Assert.That(needs.Single()).IsEqualTo(AttentionReason.NoStopsAhead);
        await Assert.That(hasSome).IsEmpty();
        await Assert.That(isNoTruck).IsEmpty();
    }

    /// <summary>Whoever closed it yesterday remembers. Thirty days later they may not.</summary>
    [Test]
    [Arguments("2027-01-11", null, "ClosedWithoutEnd")]
    [Arguments("2027-01-12", null, "")]
    [Arguments("2027-01-11", "2027-06-01", "")]
    public async Task ClosureWithNoEnd_IsToldThirtyDaysAfterItBegan(string first, string? last, string expected)
    {
        var timetable = Palermo with { Periods = [ClosedFrom(first, last)] };

        var needs = AttentionReasons.Of(TimetableBuilder.InService, true, Noon, true, false, timetable, Noon);

        await Assert.That(string.Join(' ', needs)).IsEqualTo(expected);
    }

    /// <summary>Whoever corrects why it is closed does not close it again: it has been closed since January.</summary>
    [Test]
    [Arguments("2027-01-31", "2027-02-01", "ClosedWithoutEnd")]
    [Arguments("2027-01-30", "2027-02-01", "")]
    [Arguments("2027-02-14", "2027-02-15", "")]
    public async Task ClosureWithNoEnd_IsCountedFromWhenItBegan_ThoughItIsSaidAgain(
        string firstUntil,
        string again,
        string expected
    )
    {
        var timetable = Palermo with
        {
            Periods = [ClosedFrom("2027-01-04", firstUntil), ClosedFrom(again, last: null)],
        };

        var needs = AttentionReasons.Of(TimetableBuilder.InService, true, Noon, true, false, timetable, Noon);

        await Assert.That(string.Join(' ', needs)).IsEqualTo(expected);
    }

    private static string Told(BranchAttention attention) =>
        string.Join(' ', attention.Events().OfType<AttentionNeeded>().Select(told => told.What));
}
