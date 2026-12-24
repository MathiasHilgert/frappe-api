using Frappe.Audit.Application.Ports;
using Frappe.Audit.Application.Retention.KeepPeriods;
using Frappe.Audit.Domain.Retention;
using Frappe.Audit.Domain.Retention.Events;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Domain;
using Frappe.Platform.Testing;

namespace Frappe.Audit.UnitTests.Retention;

/// <summary>When the upkeep of the audit is done, and when somebody has to be told that it is not.</summary>
public sealed class KeepPeriodsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 3, 20, 0, TimeSpan.Zero);

    [Test]
    public async Task PeriodInUse_StaysWrittenDown_AndIsLateAfterADay()
    {
        World world = new() { IsInUse = true };
        world.Has(AuditBranch.Access, new(2025, 11, 1));

        await world.RunAsync(Now);
        var soon = await world.BehindAsync(Now.AddHours(1));
        var late = await world.BehindAsync(Now.AddHours(25));
        world.IsInUse = false;
        var done = await world.BehindAsync(Now.AddHours(26));

        await Assert.That(soon).IsEmpty();
        await Assert.That(late).IsEquivalentTo(["purge"]);
        await Assert.That(done).IsEmpty();
        await Assert.That(world.Purges.Single().PurgedAt).IsEqualTo(Now.AddHours(26));
        await Assert
            .That(((IAggregateRoot)world.Purges.Single()).DomainEvents.OfType<PeriodPurged>().Count())
            .IsEqualTo(1);
    }

    /// <summary>An hour passes between writing it down and ending it, and a wrong setting is put right in it.</summary>
    [Test]
    public async Task PeriodThatIsNotOverAnyMore_Stays_AndIsNotLate()
    {
        World world = new() { AccessDays = 30 };
        world.Has(AuditBranch.Access, new(2026, 9, 1));

        await world.RunAsync(Now);
        world.AccessDays = 365;
        var behind = await world.BehindAsync(Now.AddHours(30));
        var isThere = world.Months.Contains(new(AuditBranch.Access, new(2026, 9, 1)));
        await world.RunAsync(Now.AddDays(300));

        await Assert.That(isThere).IsTrue();
        await Assert.That(behind).IsEmpty();
        await Assert
            .That(world.Purges.Single(purge => purge.Starts == new DateOnly(2026, 9, 1)).PurgedAt)
            .IsEqualTo(Now.AddDays(300));
    }

    /// <summary>It went, whatever is kept from now on: nobody would say so any more.</summary>
    [Test]
    public async Task PeriodThatWentBeforeTheSettingWasPutRight_IsSettledOnce()
    {
        World world = new() { AccessDays = 30 };
        world.Has(AuditBranch.Access, new(2026, 9, 1));
        await world.RunAsync(Now);
        world.Months.RemoveAll(month => month.Starts == new DateOnly(2026, 9, 1));
        world.AccessDays = 365;

        await world.RunAsync(Now.AddHours(1));
        await world.RunAsync(Now.AddHours(2));

        var purge = world.Purges.Single();
        await Assert.That(purge.PurgedAt).IsEqualTo(Now.AddHours(1));
        await Assert.That(((IAggregateRoot)purge).DomainEvents.OfType<PeriodPurged>().Count()).IsEqualTo(1);
    }

    /// <summary>An address with no entry is nobody's, and whoever is erased would leave it behind.</summary>
    [Test]
    public async Task WhereItWasDoneFrom_GoesBeforeItsEntries()
    {
        World world = new();
        foreach (var branch in (AuditBranch[])[AuditBranch.Activity, AuditBranch.Access, AuditBranch.Device])
            world.Has(branch, new(2024, 3, 1));
        world.Has(AuditBranch.Address, new(2024, 3, 4));

        await world.RunAsync(Now);
        await world.RunAsync(Now.AddHours(1));

        await Assert.That(world.Dropped.Take(2)).IsEquivalentTo([AuditBranch.Address, AuditBranch.Device]);
        await Assert.That(world.Dropped.Count).IsEqualTo(4);
    }

    /// <summary>Whoever writes waits each time the audit is asked for: with many periods to end, for minutes.</summary>
    [Test]
    public async Task AuditInUse_IsNotAskedForAgainInTheSameRun()
    {
        World world = new();
        for (var month = 1; month <= 6; month++)
            world.Has(AuditBranch.Access, new(2025, month, 1));

        await world.RunAsync(Now);
        world.IsInUse = true;
        await world.RunAsync(Now.AddHours(1));
        var asked = world.Asked;
        world.IsInUse = false;
        await world.RunAsync(Now.AddHours(2));

        await Assert.That(asked).IsLessThanOrEqualTo(1);
        await Assert.That(world.Purges.Count(purge => purge.PurgedAt is null)).IsEqualTo(0);
    }

    [Test]
    public async Task NoRoomForNextMonth_IsTold()
    {
        World world = new();
        world.Months.Remove(new(AuditBranch.Device, new(2027, 1, 1)));

        await Assert.That(await world.BehindAsync(Now)).IsEquivalentTo(["room"]);
    }

    [Test]
    [Arguments(2025, 12, false)]
    [Arguments(2025, 11, true)]
    public async Task Period_IsOverWhenItsLastMomentIs(int year, int month, bool isOver)
    {
        RetentionPolicy policy = new(Days(730), Days(365), Days(90), Days(365));

        await Assert.That(policy.IsOver(new(KeptKind.Access, new(year, month, 1)), Now)).IsEqualTo(isOver);
    }

    /// <summary>A week of addresses ends on a day of its own, and not with a month.</summary>
    [Test]
    public async Task WeekOfAddresses_EndsAfterSevenDays()
    {
        KeptPeriod week = new(KeptKind.Address, new(2026, 12, 28));

        await Assert.That(week.Ends).IsEqualTo(new DateOnly(2027, 1, 4));
        await Assert.That(week.Holds(new(2027, 1, 3))).IsTrue();
        await Assert.That(week.Holds(new(2027, 1, 4))).IsFalse();
    }

    private static TimeSpan Days(int days) => TimeSpan.FromDays(days);

    private sealed class World : IAuditPeriods, IPurgeRepository, IAfterCommit
    {
        public World()
        {
            foreach (var branch in Enum.GetValues<AuditBranch>())
                Has(branch, branch == AuditBranch.Address ? new(2027, 1, 18) : new(2027, 1, 1));
        }

        public bool IsInUse { get; set; }

        public int AccessDays { get; set; } = 365;

        /// <summary>How many times the audit was asked for, to end a period.</summary>
        public int Asked { get; private set; }

        public List<AuditPeriod> Months { get; } = [];

        public List<AuditBranch> Dropped { get; } = [];

        public List<Purge> Purges { get; } = [];

        public void Has(AuditBranch branch, DateOnly starts) => Months.Add(new(branch, starts));

        public async Task RunAsync(DateTimeOffset at)
        {
            RetentionPolicy policy = new(Days(730), Days(AccessDays), Days(90), Days(365));
            var result = await new KeepPeriodsHandler(this, this, policy, this).Handle(new(at), CancellationToken.None);
            await Assert.That(result.IsSuccess).IsTrue();
        }

        /// <summary>What a run says is behind.</summary>
        public async Task<string[]> BehindAsync(DateTimeOffset at)
        {
            using MetricRecorder behind = new("frappe.audit.upkeep.behind");
            await RunAsync(at);
            return [.. behind.Measurements.Select(one => (string)one.Labels["frappe.audit.upkeep"]!)];
        }

        public Task<bool> PrepareAsync(int months, CancellationToken cancellationToken) => Task.FromResult(!IsInUse);

        public Task<IReadOnlyList<AuditPeriod>> ListAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<AuditPeriod>>([.. Months]);

        public Task<long> SizeAsync(AuditBranch branch, CancellationToken cancellationToken) => Task.FromResult(1L);

        public Task<DateTimeOffset?> OldestAsync(AuditBranch branch, CancellationToken cancellationToken) =>
            Task.FromResult<DateTimeOffset?>(null);

        public Task<long> CountAsync(AuditBranch branch, DateOnly starts, CancellationToken cancellationToken) =>
            Task.FromResult(7L);

        public Task<bool> DropAsync(AuditBranch branch, DateOnly starts, CancellationToken cancellationToken)
        {
            Asked++;
            if (IsInUse)
                return Task.FromResult(false);

            Dropped.Add(branch);
            Months.RemoveAll(month => month.Branch == branch && month.Starts == starts);

            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<Purge>> ListOpenAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Purge>>([.. Purges.Where(purge => purge.PurgedAt is null)]);

        public void Add(Purge purge) => Purges.Add(purge);

        public void Run(Action action) => action();

        public ValueTask RunAsync(Func<CancellationToken, ValueTask> action, CancellationToken cancellationToken) =>
            action(cancellationToken);
    }
}
