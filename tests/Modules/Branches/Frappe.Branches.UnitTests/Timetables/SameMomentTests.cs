using System.Globalization;
using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Branches.CloseBranch;
using Frappe.Branches.Application.Branches.RelocateBranch;
using Frappe.Branches.Application.Mails;
using Frappe.Branches.Application.Options;
using Frappe.Branches.Application.Ports;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Application.Schedules.EndLiveChange;
using Frappe.Branches.Application.Schedules.LoadDate;
using Frappe.Branches.Application.Schedules.LoadPeriod;
using Frappe.Branches.Application.Schedules.SetSpecialDate;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Openings;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Profiles;
using Frappe.Branches.Domain.Schedules;
using Frappe.Branches.Domain.Schedules.Events;
using Frappe.Branches.Domain.Timetables;
using Frappe.Branches.UnitTests.Holidays;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.Time.Testing;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Timetables;

/// <summary>
/// What is changed at the moment, through its handlers, within one second and with clocks that do not agree.
/// </summary>
public sealed class SameMomentTests
{
    private readonly FakeTimeProvider _clock = new(Second("12:00:00.000"));
    private readonly World _world = new();

    /// <summary>A pause of delivery is ended at .200, and at .700 pickup is paused.</summary>
    [Test]
    public async Task ChangeThatWasEndedInTheSameSecond_IsNotToldAsInForce()
    {
        _clock.SetUtcNow(Second("12:00:00.000"));
        var delivery = await StartAsync(LiveScope.Delivery, isOpen: false);
        _clock.SetUtcNow(Second("12:10:10.200"));
        Must(await EndAsync(delivery));

        _clock.SetUtcNow(Second("12:10:10.700"));
        var pickup = await StartAsync(LiveScope.Pickup, isOpen: false);

        var told = _world.Schedule.Events().OfType<ScheduleLiveChanged>().Last().Schedule.InForce;
        await Assert.That(string.Join(' ', told.Select(change => change.Service))).IsEqualTo("Pickup");
        await Assert.That(told.Single().Id.Value).IsEqualTo(pickup.Id);
    }

    /// <summary>What had ended is written down as ended before it was.</summary>
    [Test]
    public async Task ChangeThatWasEndedInTheSameSecond_KeepsWhenItEnded()
    {
        var first = await StartAsync(LiveScope.All, isOpen: false);
        _clock.SetUtcNow(Second("12:10:10.200"));
        Must(await EndAsync(first));

        _clock.SetUtcNow(Second("12:10:10.700"));
        await StartAsync(LiveScope.All, isOpen: false);

        await Assert
            .That(_world.Schedule.Live.Single(change => change.Id.Value == first.Id).EndedAt)
            .IsEqualTo(Second("12:10:10.200"));
    }

    /// <summary>Delivery is opened at .200, and at .700 everything is paused.</summary>
    [Test]
    [Arguments("12:10:10.700")]
    [Arguments("12:10:11.100")]
    public async Task PausingEverything_StopsWhatWasOpenedOnItsOwnJustBefore(string pausedAt)
    {
        _clock.SetUtcNow(Second("12:10:10.200"));
        await StartAsync(LiveScope.Delivery, isOpen: true);

        _clock.SetUtcNow(Second(pausedAt));
        await StartAsync(LiveScope.All, isOpen: false);

        // Until the end of what was opened, and not for that second alone.
        await Assert.That(DeliveryAt("12:20:00.000")).IsFalse();
    }

    /// <summary>
    /// The risk of an exact instant. Whoever closes the branch reads the clock and then waits for the schedule, which
    /// somebody who pauses holds: what they start is later than that reading.
    /// </summary>
    [Test]
    [Arguments("12:10:10.200", "12:10:10.700")]
    [Arguments("12:10:10.200", "12:10:11.100")]
    public async Task ClosingForGood_EndsWhatStartedWhileItWaited(string closesAt, string pausesAt)
    {
        _clock.SetUtcNow(Second(closesAt));
        _world.WhileItWaits = async () =>
        {
            _clock.SetUtcNow(Second(pausesAt));
            await StartAsync(LiveScope.All, isOpen: false);
        };

        Must(
            await new CloseBranchHandler(_world, _world, _world, _world, Mails(), _clock).Handle(
                new(_world.Branch.Id, World.Sold),
                CancellationToken.None
            )
        );

        await Assert.That(_world.Schedule.Live.Single().EndedAt).IsNotNull();
    }

    /// <summary>The same risk between two servers: the clock of the second one is behind.</summary>
    [Test]
    [Arguments("12:10:10.700", "12:10:10.200")]
    [Arguments("12:10:11.100", "12:10:10.900")]
    public async Task ServerWhoseClockIsBehind_EndsTheOneOfTheSameScope(string first, string second)
    {
        _clock.SetUtcNow(Second(first));
        var before = await StartAsync(LiveScope.All, isOpen: false);

        World behind = new(_world);
        FakeTimeProvider clock = new(Second(second));
        await StartAsync(LiveScope.All, isOpen: true, behind, clock);

        await Assert.That(_world.Schedule.Live.Single(change => change.Id.Value == before.Id).EndedAt).IsNotNull();
        await Assert.That(DeliveryAt("12:20:00.000")).IsTrue();
    }

    /// <summary>The same risk when it is ended: the answer is a success, so it has to be over.</summary>
    [Test]
    [Arguments("12:10:10.700", "12:10:10.200")]
    [Arguments("12:10:11.100", "12:10:10.900")]
    public async Task ServerWhoseClockIsBehind_EndsWhatItSaysItEnded(string started, string ended)
    {
        _clock.SetUtcNow(Second(started));
        var pause = await StartAsync(LiveScope.All, isOpen: false);

        Must(
            await new EndLiveChangeHandler(new(_world, _world, _clock), new FakeTimeProvider(Second(ended))).Handle(
                new(_world.Branch.Id, new(pause.Id), IsOpen: false),
                CancellationToken.None
            )
        );

        await Assert.That(_world.Schedule.Live.Single().EndedAt).IsNotNull();
    }

    /// <summary>
    /// And when it changes something else: a pause that began by the clock of the other one is told, and one that ended
    /// is not.
    /// </summary>
    [Test]
    [Arguments(false, 1)]
    [Arguments(true, 0)]
    public async Task ServerWhoseClockIsBehind_TellsWhatTheOtherOneDid(bool isEnded, int inForce)
    {
        _clock.SetUtcNow(Second("12:10:10.700"));
        var pause = await StartAsync(LiveScope.All, isOpen: false);
        _clock.SetUtcNow(Second("12:10:10.800"));
        if (isEnded)
            Must(await EndAsync(pause));

        await ChangeAsync("date of one", new(Second("12:10:10.400")));

        await Assert.That(ToldInForce()).IsEqualTo(inForce);
    }

    /// <summary>
    /// Whoever changes something else of the schedule waits for its row too, and tells which pauses are in force: one
    /// that began meanwhile is.
    /// </summary>
    [Test]
    [Arguments("date of one")]
    [Arguments("date of a group")]
    [Arguments("period of a group")]
    [Arguments("another place")]
    public async Task PauseThatBeganWhileItWaited_IsToldAsInForce(string change)
    {
        _clock.SetUtcNow(Second("12:00:00.000"));
        _world.WhileItWaits = async () =>
        {
            _clock.SetUtcNow(Second("12:01:00.000"));
            await StartAsync(LiveScope.All, isOpen: false, new(_world), _clock);
        };

        await ChangeAsync(change);

        await Assert.That(ToldInForce()).IsEqualTo(1);
    }

    /// <summary>The same with one that somebody ended meanwhile: it is not.</summary>
    [Test]
    [Arguments("date of one")]
    [Arguments("date of a group")]
    [Arguments("period of a group")]
    [Arguments("another place")]
    public async Task PauseThatWasEndedWhileItWaited_IsNotToldAsInForce(string change)
    {
        var pause = await StartAsync(LiveScope.All, isOpen: false);
        _clock.SetUtcNow(Second("12:01:00.000"));
        _world.WhileItWaits = async () =>
        {
            _clock.SetUtcNow(Second("12:02:00.000"));
            World others = new(_world);
            Must(
                await new EndLiveChangeHandler(new(others, others, _clock), _clock).Handle(
                    new(_world.Branch.Id, new(pause.Id), IsOpen: false),
                    CancellationToken.None
                )
            );
        };

        await ChangeAsync(change);

        await Assert.That(ToldInForce()).IsEqualTo(0);
    }

    private static DateTimeOffset Second(string text) =>
        new(
            DateTime.ParseExact("2027-02-10 " + text, "yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
            TimeSpan.FromHours(-3)
        );

    private static async Task<LiveChangeResponse> StartAsync(
        LiveScope scope,
        bool isOpen,
        World world,
        FakeTimeProvider clock
    )
    {
        var until = LiveEnd.Create(minutes: 60, until: null, restOfDay: false).Value;
        var started = await new LiveChanges(new(world.Others, world, clock), clock).StartAsync(
            world.Branch.Id,
            scope,
            isOpen,
            until,
            reason: null,
            CancellationToken.None
        );
        return started.Value;
    }

    /// <summary>Of a business with no owners, so none leaves.</summary>
    private BranchMails Mails()
    {
        NobodyToWriteTo nobody = new();
        return new(_world, nobody, null!, nobody, null!);
    }

    private int ToldInForce() => _world.Schedule.Events().OfType<ScheduleChanged>().Last().Schedule.InForce.Count;

    private async Task ChangeAsync(string change, FakeTimeProvider? itsOwn = null)
    {
        var clock = itsOwn ?? _clock;
        HeldSchedules held = new(_world, _world, clock);
        ClosingReasons reasons = new(_world);
        var id = _world.Branch.Id;
        switch (change)
        {
            case "date of one":
                Must(
                    await new SetSpecialDateHandler(held, reasons, NoQuestions.Answers(), clock).Handle(
                        new(id, ClosedOn("2027-02-20")),
                        CancellationToken.None
                    )
                );
                break;
            case "date of a group":
                var date = await new LoadDateHandler(
                    new(held, new Spanish(), clock),
                    reasons,
                    NoQuestions.Answers()
                ).Handle(new([id], ClosedOn("2027-02-20"), Loading.LeavesWhatThereIs), CancellationToken.None);
                await Assert.That(date.Value.Results.Single().Outcome).IsEqualTo(GroupOutcome.Loaded);
                break;
            case "period of a group":
                var period = await new LoadPeriodHandler(new(held, new Spanish(), clock), reasons).Handle(
                    new([id], ClosedFrom("2027-02-20", "2027-02-21"), Loading.LeavesWhatThereIs),
                    CancellationToken.None
                );
                await Assert.That(period.Value.Results.Single().Outcome).IsEqualTo(GroupOutcome.Loaded);
                break;
            default:
                Must(
                    await new RelocateBranchHandler(
                        _world,
                        _world,
                        _world,
                        new(new CityOf("America/Argentina/Cordoba")),
                        Mails(),
                        new(_world, _world, Mails(), _world),
                        NoQuestions.InForce(new CityOf("America/Argentina/Cordoba")),
                        clock
                    ).Handle(
                        new(id, World.Somewhere, new("AR-14014010"), ConfirmsDistance: true),
                        CancellationToken.None
                    )
                );
                break;
        }
    }

    private bool DeliveryAt(string text) =>
        Opening
            .At(
                isBusinessActive: true,
                TimetableBuilder.InService,
                EveryService,
                _world.Schedule.AsTimetable(hasStops: false),
                Second(text)
            )
            .Services[Service.Delivery]
            .IsOpen;

    private Task<LiveChangeResponse> StartAsync(LiveScope scope, bool isOpen) =>
        StartAsync(scope, isOpen, _world, _clock);

    private ValueTask<Result> EndAsync(LiveChangeResponse change) =>
        new EndLiveChangeHandler(new(_world, _world, _clock), _clock).Handle(
            new(_world.Branch.Id, new(change.Id), change.IsOpen),
            CancellationToken.None
        );

    private sealed class Spanish : ICurrentLocale
    {
        public Locale Locale => BranchBuilder.Spanish;
    }

    /// <summary>A business with no owners, so no mail leaves.</summary>
    private sealed class NobodyToWriteTo : IBusinessesFacade, ICurrentPrincipal
    {
        public PrincipalKind Kind => PrincipalKind.User;

        public Actor Actor => throw new NotSupportedException();

        public string? SubjectId { get; } = Guid.CreateVersion7().ToString();

        public string? SessionId => null;

        public DateTimeOffset? ProvenAt => null;

        public TenantId? TenantId => null;

        public ValueTask<Result<IReadOnlyList<Guid>>> ListOwnersAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(Result.Of<IReadOnlyList<Guid>>([]));

        public ValueTask<Result<BusinessFacts>> GetAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<Result<ReadOnlyMemory<byte>?>> GetMailLogoAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    /// <summary>One branch in service with its schedule, which is closed at noon.</summary>
    private sealed class World
        : IScheduleRepository,
            IBranchReader,
            IBranchRepository,
            IBranchProfileRepository,
            IBranchOptions,
            IWriteFirst
    {
        public static readonly ClosingReasonCode Sold = new("sold");

        public static readonly Address Somewhere = Address.Of(
            new("Honduras", "5500", null, null, null, null, null, AddressSource.ByHand)
        );

        private static readonly LocalizedText SoldText = LocalizedText.FromStorage(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = "Sold" }
        );

        public World()
        {
            Branch = Working();
            Schedule = Schedule.Of(Branch.Id, BuenosAires, BranchBuilder.Now);
            Must(Schedule.Plan(HoursOf(Day("19:00-01:00")), BranchInPreparation, EveryService, BranchBuilder.Now));
        }

        /// <summary>The same rows, seen from another server.</summary>
        public World(World other) => (Branch, Schedule) = (other.Branch, other.Schedule);

        public Branch Branch { get; }

        public Schedule Schedule { get; }

        /// <summary>What another request does between the ask for the row of the schedule and its answer.</summary>
        public Func<Task>? WhileItWaits { get; set; }

        /// <summary>The rows as that other request holds them: it waits for nobody.</summary>
        public IScheduleRepository Others => WhileItWaits is null ? this : new World(this);

        async Task<Schedule?> IScheduleRepository.HoldAsync(BranchId branch, CancellationToken cancellationToken)
        {
            if (WhileItWaits is { } others)
                await others();

            return Schedule;
        }

        Task<Branch?> IBranchRepository.HoldAsync(BranchId id, CancellationToken cancellationToken) =>
            Task.FromResult<Branch?>(Branch);

        Task<BranchProfile?> IBranchProfileRepository.HoldAsync(BranchId branch, CancellationToken cancellationToken) =>
            Task.FromResult<BranchProfile?>(BranchProfile.Of(branch, BranchBuilder.Spanish, []));

        public Task<BranchRoom> RoomAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<WholeBranch>> ListInServiceAsync(
            DateTimeOffset now,
            BranchId? after,
            int take,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<WholeBranch?> FindWholeAsync(BranchId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<BranchProfile?> FindProfileAsync(BranchId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<StoredBranch?> FindAsync(BranchId id, CancellationToken cancellationToken) =>
            Task.FromResult<StoredBranch?>(new(Branch, Schedule, HasStops: false));

        /// <summary>As it was committed: whoever is closing it did not finish.</summary>
        public Task<TypedBranch?> FindBranchAsync(BranchId id, CancellationToken cancellationToken) =>
            Task.FromResult<TypedBranch?>(new(Working(), HasStops: false));

        async Task<IReadOnlyList<Schedule>> IScheduleRepository.HoldAsync(
            IReadOnlyCollection<BranchId> branches,
            CancellationToken cancellationToken
        ) => [(await ((IScheduleRepository)this).HoldAsync(Branch.Id, cancellationToken))!];

        public Task<IReadOnlyList<StoredBranch>> FindAsync(
            IReadOnlyCollection<BranchId> ids,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<StoredBranch>> ListWorkingAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<TypedBranch>> FindBranchesAsync(
            IReadOnlyCollection<BranchId> ids,
            CancellationToken cancellationToken
        ) => Task.FromResult<IReadOnlyList<TypedBranch>>([new(Branch, HasStops: false)]);

        public Task<IReadOnlyList<Branch>> HoldEndingAsync(
            DateOnly day,
            BranchId? but,
            bool waits,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public ValueTask<T> RunAsync<T>(Func<CancellationToken, ValueTask<T>> work, CancellationToken cancellationToken)
            where T : IOutcome<T> => throw new NotSupportedException();

        public Task<ClosingReason?> FindReasonAsync(ClosingReasonCode code, CancellationToken cancellationToken) =>
            Task.FromResult<ClosingReason?>(ClosingReason.List(Sold, SoldText, position: 0, isForGood: true));

        public Task<IReadOnlyList<WholeBranch>> ListAsync(
            bool areClosedForGood,
            DateTimeOffset now,
            BranchId? after,
            int take,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<StoredOptions> ReadAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<BranchType?> FindTypeAsync(BranchTypeCode code, CancellationToken cancellationToken) =>
            Task.FromResult<BranchType?>(null);

        public Task<IReadOnlySet<MomentCode>> OfferedAsync(
            IReadOnlyCollection<MomentCode> moments,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<IReadOnlySet<TagCode>> OfferedAsync(
            IReadOnlyCollection<TagCode> tags,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<Branch?> GetAsync(BranchId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public DateTimeOffset CreatedAt(Branch branch) => throw new NotSupportedException();

        public void Add(Schedule schedule) => throw new NotSupportedException();

        public void Add(Branch branch) => throw new NotSupportedException();

        public void Add(BranchProfile profile) => throw new NotSupportedException();

        public void Remove(Branch branch) => throw new NotSupportedException();

        /// <summary>One in service that serves in every way.</summary>
        private static Branch Working()
        {
            var branch = BranchBuilder.InService();
            Must(branch.Edit(new() { Offers = [.. EveryService] }, Today, BranchBuilder.Now));
            return branch;
        }
    }
}
