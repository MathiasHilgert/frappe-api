using System.Diagnostics.CodeAnalysis;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Openings;
using Frappe.Branches.Domain.Timetables;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Openings;

/// <summary>
/// What holds of any timetable around the days the clocks change. It is asked at each instant where something of these
/// cases may change, and a minute before and after: every minute of the week took eight seconds, and the mutation runs
/// it for each mutant.
/// </summary>
[SuppressMessage("Security", "CA5394:Do not use insecure randomness", Justification = "The same cases on every run.")]
public sealed class OpeningPropertyTests
{
    private static readonly string[] DayEnds = ["00:00", "01:30", "02:30", "05:00", "08:00"];

    /// <summary>When a day or a shift of these cases begins or ends, and when the clocks change.</summary>
    private static readonly HashSet<TimeOnly> ClockTimes =
    [
        .. new[] { "02:00", "03:00", "10:00", "13:00", "15:00", "16:00", "19:00", "20:00", "21:00", "23:50" }
            .Concat(DayEnds)
            .Select(Time),
    ];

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
            var asked = MinutesToAsk(timetable, start)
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

    /// <summary>
    /// The minutes of a week when a clock of the branch shows one of the hours of these cases, or when what is changed
    /// now begins or ends, each with the one before and the one after. The clocks are read without the code under test.
    /// </summary>
    private static IEnumerable<int> MinutesToAsk(Timetable timetable, DateTimeOffset start)
    {
        TimeZoneInfo[] zones =
        [
            .. timetable
                .Rules.Select(rule => rule.Zone)
                .Distinct()
                .Select(zone => TimeZoneInfo.FindSystemTimeZoneById(zone.Value)),
        ];
        var live = timetable
            .Live.SelectMany(change => new[] { change.From, change.End })
            .Select(at => (int)(at - start).TotalMinutes);
        return Enumerable
            .Range(0, 7 * 24 * 60)
            .Where(minute => minute % 10 == 0)
            .Where(minute =>
                zones.Any(zone =>
                    ClockTimes.Contains(
                        TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(start.AddMinutes(minute), zone).DateTime)
                    )
                )
            )
            .Concat(live)
            .SelectMany(minute => new[] { minute - 1, minute, minute + 1 })
            .Distinct()
            .Order();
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
        var live = new LiveChange(
            LiveChangeId.New(),
            Service: null,
            random.Next(2) == 0,
            from,
            from.AddMinutes(random.Next(1, 300)),
            Reason: null
        );
        var closed = Period.Create(PeriodId.New(), monday.AddDays(2), monday.AddDays(3), hours: null).Value;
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
