using System.Diagnostics.CodeAnalysis;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Openings;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Openings;

/// <summary>What holds of any timetable, asked minute by minute around the days the clocks change.</summary>
[SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "The same cases on every run.")]
public sealed class OpeningPropertyTests
{
    private static readonly string[] DayEnds = ["00:00", "01:30", "02:30", "05:00", "08:00"];
    private static readonly string[] Mondays = ["2027-03-08", "2027-11-01", "2026-12-21"];

    [Test]
    public async Task AnyTimetable_HasOneDayForEachInstant_AndSaysTheFirstChange()
    {
        var random = new Random(20261229);
        List<string> wrong = [];
        for (var round = 0; round < 60; round++)
        {
            var timetable = Any(random, out var start);
            var lastDay = random.Next(3) == 0 ? DateOnly.FromDateTime(start.UtcDateTime).AddDays(4) : (DateOnly?)null;
            var life = InService with { LastDay = lastDay };
            var asked = Enumerable
                .Range(0, 7 * 24 * 60)
                .Select(minute => Opening.At(true, life, EveryService, timetable, start.AddMinutes(minute)))
                .ToArray();

            // From the end to the start, so that the next change that was seen is known at each minute.
            DateTimeOffset? change = null;
            for (var at = asked.Length - 2; at >= 0; at--)
            {
                var (now, next) = (asked[at], asked[at + 1]);
                if (next.Branch.IsOpen != now.Branch.IsOpen)
                    change = next.AsOf;

                var bounds = timetable.BoundsOf(now.BusinessDay);
                var said = now.Branch.IsOpen ? now.Branch.OpenUntil : now.Branch.OpensAt;
                (string Property, bool Holds)[] properties =
                [
                    ("the day holds the instant", bounds.Start <= now.AsOf && now.AsOf < bounds.End),
                    ("no day is skipped", next.BusinessDay.DayNumber - now.BusinessDay.DayNumber is 0 or 1),
                    ("no orders while it is closed", now.Branch.IsOpen || !now.Branch.AcceptsOrders),
                    ("nothing after the last day", !now.Branch.IsOpen || !(now.BusinessDay > lastDay)),
                    ("the change that is said is the first", change is null || said == change),
                ];
                wrong.AddRange(
                    properties.Where(one => !one.Holds).Select(one => $"{one.Property}: round {round}, {now.AsOf:O}")
                );
            }
        }

        await Assert.That(wrong.Take(5)).IsEmpty();
    }

    private static Timetable Any(Random random, out DateTimeOffset start)
    {
        var monday = Date(random.GetItems(Mondays, 1)[0]);
        start = new(monday.ToDateTime(new(12, 0)), TimeSpan.Zero);
        var (before, after) = random.Next(2) == 0 ? (NewYork, BuenosAires) : (NewYork, NewYork);
        var changes = monday.AddDays(random.Next(1, 7));

        DayHours[] choices =
        [
            DayHours.Closed,
            DayHours.AllDay,
            Day("10:00-15:00"),
            Day("10:00-13:00", "13:00-16:00"),
            Day("10:00-13:00", "19:00-23:50"),
            Day("20:00-02:30"),
            Day("21:00-01:30"),
        ];
        var week = Week.Create(Week.Days.ToDictionary(day => day, _ => random.GetItems(choices, 1)[0])).Value;
        var dates = Enumerable
            .Range(0, random.Next(3))
            .Select(_ => monday.AddDays(random.Next(7)))
            .Distinct()
            .Select(day => new SpecialDate(
                day,
                new(random.GetItems(choices, 1)[0], new Dictionary<Service, DayHours>())
            ));
        var from = start.AddMinutes(random.Next(5 * 24 * 60));
        var live = new LiveChange(null, random.Next(2) == 0, from, from.AddMinutes(random.Next(1, 300)), EndedAt: null);
        var closed = Period.Create(monday.AddDays(2), monday.AddDays(3), hours: null).Value;
        DayRule[] rules =
        [
            new(DateOnly.MinValue, before, Time(random.GetItems(DayEnds, 1)[0])),
            new(changes, after, Time(random.GetItems(DayEnds, 1)[0])),
        ];
        return Of(new(week, LastOrder.Create(random.Next(60)).Value, new Dictionary<Service, ServiceHours>())) with
        {
            Rules = rules,
            Dates = Dates([.. dates]),
            Periods = random.Next(3) == 0 ? [closed] : [],
            Live = random.Next(2) == 0 ? [live] : [],
        };
    }
}
