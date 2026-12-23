using System.Diagnostics.Metrics;
using System.Security.Cryptography;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Caching;
using Frappe.Platform.Persistence.Internal.Audit;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>Which entries are the same, which of them are only counted, and what is told of those.</summary>
public sealed class AuditRepetitionsTests
{
    /// <summary>The id of an account, which is of nothing else.</summary>
    private const string Account = "0193b3a0-0000-7000-8000-00000000000f";

    private static readonly DateTimeOffset At = new(2026, 12, 23, 12, 3, 4, 567, TimeSpan.Zero);
    private static readonly TenantId Tenant = new(Guid.Parse("0193b3a0-0000-7000-8000-000000000001"));

    [Test]
    public async Task FirstOnes_AreWritten_AndTheRestIsCounted()
    {
        FakeRepetitionStore store = new() { Left = 5 };
        List<bool> counted = [];

        for (var one = 0; one < 8; one++)
            counted.Add(await CountAsync(store, Entry()));

        await Assert.That(string.Join(' ', counted)).IsEqualTo("False False False False False True True True");
        await Assert.That(store.Window).IsEqualTo(new SharedWindow(5, TimeSpan.FromMinutes(10), Slides: false));
        await Assert.That(store.Counts.Single().Key).IsEqualTo(store.Tallies.Single().Id);
        await Assert.That(store.Counts.Single().Value).IsEqualTo(3);
    }

    [Test]
    public async Task StoreThatDoesNotAnswer_LeavesEveryOneToBeWritten()
    {
        FakeRepetitionStore silent = new() { Left = null };
        FakeRepetitionStore half = new() { CountersAreDown = true };

        await Assert.That(await CountAsync(silent, Entry())).IsFalse();
        await Assert.That(await CountAsync(half, Entry())).IsFalse();
        await Assert.That(half.Tallies).IsEmpty();
    }

    [Test]
    [Arguments(7)]
    [Arguments(10)]
    [Arguments(25)]
    public async Task Tally_EndsWithTheWindowThatCountsIt_AndIsAnotherOneInTheNext(int minutes)
    {
        FakeRepetitionStore store = new();
        var window = TimeSpan.FromMinutes(minutes);

        await Repetitions(store, window).CountAsync(Entry(), CancellationToken.None);
        await Repetitions(store, window).CountAsync(Entry() with { At = At + window }, CancellationToken.None);

        // The windows of the store start with the clock of Unix.
        var length = window.TotalMilliseconds;
        var end = (long)((Math.Floor(At.ToUnixTimeMilliseconds() / length) + 1) * length);
        await Assert
            .That(store.Tallies.Select(tally => tally.DueAt.ToUnixTimeMilliseconds()))
            .IsEquivalentTo([end + 30_000, end + (long)length + 30_000]);
    }

    [Test]
    public async Task WhoWhatAndWhere_TellTwoApart_AndWhatTheCallerMadeUpDoesNot()
    {
        var entry = Entry();

        await Assert
            .That(await AreSameAsync(entry, entry with { Id = Guid.NewGuid(), SessionId = "another" }))
            .IsTrue();
        await Assert
            .That(await AreSameAsync(entry, entry with { Source = new("203.0.113.7", "Firefox, Linux") }))
            .IsTrue();
        // The session of somebody may be in the hands of somebody else.
        await Assert.That(await AreSameAsync(entry, entry with { Source = new("198.51.100.1", null) })).IsFalse();
        await Assert.That(await AreSameAsync(entry, entry with { Actor = Actor.Person("7f3b", "Ana") })).IsFalse();
        await Assert.That(await AreSameAsync(entry, entry with { Action = "widgets.other" })).IsFalse();
        await Assert.That(await AreSameAsync(entry, entry with { TenantId = null })).IsFalse();
        await Assert.That(await AreSameAsync(About("identity.subject", "1"), About("identity.subject", "2"))).IsFalse();
        await Assert.That(await AreSameAsync(About("platform.tenant", "1"), About("platform.tenant", "2"))).IsTrue();
    }

    [Test]
    public async Task WhatIsTold_IsTheFirstOne_WithHowMany_AtTheEndOfTheWindow()
    {
        FakeRepetitionStore store = new();
        var entry = Entry() with
        {
            Reason = "because",
            Initiator = new("person", "9"),
            Targets = [new("widgets.widget", "1", "Blue", Change: null, Fields: null)],
        };
        for (var one = 0; one < 41; one++)
            await CountAsync(store, entry);

        var told = (await ReadAsync(store))!.Value;

        await Assert.That(told.IsLost).IsFalse();
        await Assert.That(told.Entry.Targets.Single()).IsEqualTo(entry.Targets.Single());
        await Assert
            .That(told.Entry with { Targets = entry.Targets })
            .IsEqualTo(entry with { At = new(2026, 12, 23, 12, 10, 0, TimeSpan.Zero), Repeated = 41 });
    }

    [Test]
    public async Task CountThatIsLost_IsStillTold_AndKnownToBeLost()
    {
        FakeRepetitionStore atTheEnd = new();
        await CountAsync(atTheEnd, Entry());
        atTheEnd.Counts.Clear();
        FakeRepetitionStore half = new();
        await CountAsync(half, Entry());
        half.Counts.Clear();
        using LostEntries lost = new("denied");

        var told = (await ReadAsync(atTheEnd))!.Value;
        await CountAsync(half, Entry());

        await Assert.That(told.IsLost).IsTrue();
        await Assert.That(told.Entry.Repeated).IsEqualTo(1);
        await Assert.That(half.Tallies.Count).IsEqualTo(1);
        await Assert.That(lost.Count).IsEqualTo(1);
    }

    [Test]
    public async Task CounterThatDoesNotAnswer_IsWaitedFor()
    {
        FakeRepetitionStore store = new();
        await CountAsync(store, Entry());
        store.CountersAreDown = true;

        await Assert.That(await ReadAsync(store)).IsNull();
    }

    /// <summary>
    /// The store keeps a count for two days, so with it down for longer there is nothing to wait for: what is told later than
    /// that would be taken for an entry somebody wrote for a day of before.
    /// </summary>
    [Test]
    [Arguments(47, 1)]
    [Arguments(49, 0)]
    public async Task CounterThatDoesNotAnswerForTwoDays_IsWaitedForNoMore(int hours, int left)
    {
        FakeRepetitionStore store = new();
        await CountAsync(store, Entry());
        store.CountersAreDown = true;
        using LostEntries lost = new("denied");
        await using var nowhere = NpgsqlDataSource.Create("Host=nowhere.invalid");
        Clock clock = new(store.Tallies[0].DueAt.AddHours(hours));
        TellRepetitionsJob job = new(
            store,
            Repetitions(store),
            new(nowhere, new(Protector(), clock)),
            clock,
            NullLogger<TellRepetitionsJob>.Instance
        );

        var told = await job.Run(new(clock.GetUtcNow()), CancellationToken.None);

        await Assert.That(told.IsFailure).IsTrue();
        await Assert.That(store.Tallies.Count).IsEqualTo(left);
        await Assert.That(lost.Count).IsEqualTo(1 - left);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task CountNobodyWroteDown_IsWrittenDownByTheNextOne(bool isSameReplica)
    {
        FakeRepetitionStore unheard = new() { AnswerIsLost = true };
        FakeRepetitionStore unwritten = new() { TalliesAreNotTaken = true };
        using LostEntries lost = new("denied");

        var first = Repetitions(unheard);
        await Assert.That(await first.CountAsync(Entry(), CancellationToken.None)).IsFalse();
        unheard.AnswerIsLost = false;
        await (isSameReplica ? first : Repetitions(unheard)).CountAsync(Entry(), CancellationToken.None);

        first = Repetitions(unwritten);
        await Assert
            .That(async () => await first.CountAsync(Entry(), CancellationToken.None))
            .Throws<TimeoutException>();
        unwritten.TalliesAreNotTaken = false;
        await (isSameReplica ? first : Repetitions(unwritten)).CountAsync(Entry(), CancellationToken.None);

        await Assert.That((await ReadAsync(unheard))!.Value.Entry.Repeated).IsEqualTo(2);
        await Assert.That((await ReadAsync(unwritten))!.Value.Entry.Repeated).IsEqualTo(2);
        // The store forgot nothing.
        await Assert.That(lost.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ReplicaThatAlreadyWroteItDown_AsksTheDatabaseNoMore_UntilTheNextWindow()
    {
        FakeRepetitionStore store = new();
        var replica = Repetitions(store);
        await replica.CountAsync(Entry(), CancellationToken.None);
        store.DatabaseIsDown = true;

        await Assert.That(await replica.CountAsync(Entry(), CancellationToken.None)).IsTrue();
        await Assert
            .That(async () => await replica.CountAsync(Entry() with { At = At.AddMinutes(10) }, CancellationToken.None))
            .Throws<TimeoutException>();
    }

    [Test]
    public async Task CountLostInTheMiddle_IsKnownByWhoeverHadWrittenItDown()
    {
        FakeRepetitionStore store = new();
        var replica = Repetitions(store);
        await replica.CountAsync(Entry(), CancellationToken.None);
        store.Counts.Clear();
        using LostEntries lost = new("denied");

        await replica.CountAsync(Entry(), CancellationToken.None);
        await replica.CountAsync(Entry(), CancellationToken.None);

        await Assert.That(lost.Count).IsEqualTo(1);
    }

    [Test]
    public async Task TwoReplicasAtOnce_AreNoLoss()
    {
        FakeRepetitionStore store = new();
        // Another replica counts it and writes it down between the two steps of this one.
        store.Opening = () =>
        {
            store.Opening = null;
            CountAsync(store, Entry()).AsTask().GetAwaiter().GetResult();
        };
        using LostEntries lost = new("denied");

        await CountAsync(store, Entry());

        await Assert.That(lost.Count).IsEqualTo(0);
        await Assert.That(store.Tallies.Count).IsEqualTo(1);
        await Assert.That(store.Counts.Single().Value).IsEqualTo(2);
    }

    [Test]
    public async Task ManyTenantsThatSomebodyNamed_AreToldWithoutBlamingOne()
    {
        FakeRepetitionStore store = new();
        await CountAsync(store, About("platform.tenant", "1"));
        await CountAsync(store, About("platform.tenant", "2"));

        var told = (await ReadAsync(store))!.Value;

        await Assert.That(told.Entry.Targets).IsEmpty();
        await Assert.That(told.Entry.Repeated).IsEqualTo(2);
    }

    /// <summary>It would be written with their name after they were erased.</summary>
    [Test]
    public async Task WhoeverIsErased_LeavesWhatWaitsToBeToldToo()
    {
        FakeRepetitionStore store = new();
        await CountAsync(store, Entry() with { Reason = "Ana asked" });

        await Repetitions(store).EraseAsync(new(Actor.PersonType, "7f3a"), CancellationToken.None);

        var told = (await ReadAsync(store))!.Value.Entry;
        await Assert.That(told.Actor).IsEqualTo(Actor.Person("7f3a", name: null));
        await Assert.That(told.Reason).IsNull();
        await Assert.That(told.Source).IsNull();
        await Assert.That(told.Action).IsEqualTo("widgets.archive_widget");
    }

    [Test]
    [Arguments(Account, Actor.PersonType, false)]
    [Arguments("another", Actor.PersonType, true)]
    [Arguments(Account, Actor.OperatorType, true)]
    public async Task TryOnTheAccountOfWhoeverIsErased_LosesWhereItWasFrom(string account, string erased, bool keeps)
    {
        FakeRepetitionStore store = new();
        await CountAsync(store, About("identity.subject", account) with { Actor = Actor.Anonymous });

        await Repetitions(store).EraseAsync(new(erased, Account), CancellationToken.None);

        await Assert.That((await ReadAsync(store))!.Value.Entry.Source is not null).IsEqualTo(keeps);
    }

    /// <summary>One nobody can read does not keep the others from being erased, and whoever erases is told.</summary>
    [Test]
    public async Task TallyNobodyReads_IsToldToWhoeverErases_AndTheRestIsErased()
    {
        FakeRepetitionStore store = new();
        await CountAsync(store, Entry());
        store.Tallies.Insert(0, store.Tallies[0] with { Id = "another" });

        var isWhole = await Repetitions(store).EraseAsync(new(Actor.PersonType, "7f3a"), CancellationToken.None);

        await Assert.That(isWhole).IsFalse();
        store.Tallies.RemoveAt(0);
        await Assert.That((await ReadAsync(store))!.Value.Entry.Actor.Name).IsNull();
    }

    [Test]
    public async Task NoteOfOneTally_IsReadInNoOther()
    {
        FakeRepetitionStore store = new();
        await CountAsync(store, Entry());
        store.Tallies[0] = store.Tallies[0] with { Id = "another" };

        await Assert.That(async () => await ReadAsync(store)).Throws<CryptographicException>();
    }

    [Test]
    public async Task NamesAndNote_SayNothingWithoutTheKey()
    {
        FakeRepetitionStore store = new();
        FakeRepetitionStore other = new();

        await CountAsync(store, Entry());
        await Repetitions(other, key: 1).CountAsync(Entry(), CancellationToken.None);

        await Assert.That(store.Names[0]).DoesNotContain("widgets");
        await Assert.That(store.Names[0]).IsNotEqualTo(other.Names[0]);
        await Assert.That(store.Tallies[0].Id).IsNotEqualTo(other.Tallies[0].Id);
        await Assert.That(store.Tallies[0].Note).DoesNotContain("Ana");
    }

    [Test]
    public async Task Entry_NeverShowsWhatIsPersonal() =>
        await Assert.That((Entry() with { Reason = "Eva asked" }).ToString()).DoesNotContain("Eva");

    private static AuditEntry Entry() =>
        new()
        {
            Id = Guid.Parse("0193b3a0-0000-7000-8000-000000000009"),
            At = At,
            Stream = AuditEntry.AccessStream,
            Kind = AuditEntry.DeniedKind,
            Result = AuditEntry.Denied,
            TenantId = Tenant,
            Module = "widgets",
            Action = "widgets.archive_widget",
            OperationId = Guid.Parse("0193b3a0-0000-7000-8000-00000000000a"),
            CorrelationId = "c",
            SessionId = "s",
            Actor = Actor.Person("7f3a", "Ana"),
            Initiator = null,
            Reason = null,
            Source = new("203.0.113.7", "Chrome, Android"),
            Targets = [],
        };

    private static AuditEntry About(string type, string id) =>
        Entry() with
        {
            Targets = [new(type, id, Name: null, Change: null, Fields: null)],
        };

    private static async Task<bool> AreSameAsync(AuditEntry one, AuditEntry other)
    {
        FakeRepetitionStore store = new();
        await CountAsync(store, one);
        await CountAsync(store, other);
        return string.Equals(store.Names[0], store.Names[1], StringComparison.Ordinal);
    }

    private static ValueTask<bool> CountAsync(FakeRepetitionStore store, AuditEntry entry) =>
        Repetitions(store).CountAsync(entry, CancellationToken.None);

    private static ValueTask<(AuditEntry Entry, bool IsLost)?> ReadAsync(FakeRepetitionStore store) =>
        Repetitions(store).ReadAsync(store.Tallies.Single(), CancellationToken.None);

    private static AuditRepetitions Repetitions(FakeRepetitionStore store, TimeSpan? window = null, byte key = 0) =>
        new(
            store,
            store,
            store,
            Protector(key),
            Options.Create(new AuditRepetitionOptions { Window = window ?? TimeSpan.FromMinutes(10) }),
            NullLogger<AuditRepetitions>.Instance
        );

    private static PersonalDataProtector Protector(byte key = 0)
    {
        PersonalDataOptions keys = new()
        {
            CurrentKeyId = "k1",
            LookupKey = Convert.ToBase64String([.. Enumerable.Repeat(key, 32)]),
        };
        keys.Keys["k1"] = Convert.ToBase64String(new byte[32]);
        return new(Options.Create(keys));
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>The entries of a kind this test lost.</summary>
    private sealed class LostEntries : IDisposable
    {
        private static readonly AsyncLocal<LostEntries?> Current = new();

        private readonly MeterListener _listener = new();

        public LostEntries(string kind)
        {
            Current.Value = this;
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Name is "frappe.platform.audit.lost")
                    listener.EnableMeasurementEvents(instrument);
            };
            _listener.SetMeasurementEventCallback<long>(
                (_, value, tags, _) =>
                {
                    if (
                        ReferenceEquals(Current.Value, this)
                        && string.Equals(tags[0].Value as string, kind, StringComparison.Ordinal)
                    )
                        Count += value;
                }
            );
            _listener.Start();
        }

        public long Count { get; private set; }

        public void Dispose() => _listener.Dispose();
    }
}
