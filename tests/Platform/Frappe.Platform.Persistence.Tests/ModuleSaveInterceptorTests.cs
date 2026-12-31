using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal;
using Frappe.Platform.Persistence.Internal.Audit;
using Frappe.Platform.Persistence.Internal.Personal;
using Frappe.Platform.Triggers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>What a save does to its entries before they are written. The change tracker needs no database.</summary>
public sealed class ModuleSaveInterceptorTests
{
    [Test]
    public async Task PartOfAPart_MovesTheVersionOfItsAggregateOnce_AndOfNoOther()
    {
        using var context = NewContext();
        var (changed, other) = (StallWithTrays(1), StallWithTrays(2));
        Store(context, changed, other);

        changed.Trays[0].Items[0].Weight = 5;
        changed.Trays[1].Items[0].Weight = 5;
        Prepare(context);

        await Assert.That(changed.Version).IsEqualTo(2);
        await Assert.That(other.Version).IsEqualTo(1);
    }

    [Test]
    public async Task PartThatIsRemoved_MovesTheVersion()
    {
        using var context = NewContext();
        var (tray, item, other) = (StallWithTrays(1), StallWithTrays(2), StallWithTrays(3));
        Store(context, tray, item, other);

        tray.Trays.RemoveAt(0);
        item.Trays[0].Items.Clear();
        Prepare(context);

        await Assert.That(tray.Version).IsEqualTo(2);
        await Assert.That(item.Version).IsEqualTo(2);
        await Assert.That(other.Version).IsEqualTo(1);
    }

    [Test]
    public async Task PartThatIsReplaced_MovesTheVersionOnce()
    {
        using var context = NewContext();
        var stall = StallWithTrays(1);
        stall.Sign = new() { Width = 1 };
        Store(context, stall);

        stall.Sign = new() { Width = 2 };
        stall.Trays[0] = new() { Code = 1, Items = [new() { Number = 1, Weight = 9 }] };
        Prepare(context);

        await Assert.That(stall.Version).IsEqualTo(2);
        var told = context.Services!.GetRequiredService<AuditTrail>().Take();
        await Assert
            .That(told[^1].Fields)
            .IsEqualTo(
                """[{"code":"trays.items.weight","part":"1/1","before":1,"after":9},{"code":"sign.width","before":1,"after":2}]"""
            );
    }

    [Test]
    public async Task AggregateThatIsDeletedWithItsParts_KeepsItsVersion()
    {
        using var context = NewContext();
        var stall = StallWithTrays(1);
        Store(context, stall);

        context.Remove(stall);
        Prepare(context);

        await Assert.That(stall.Version).IsEqualTo(1);
    }

    /// <summary>
    /// Each part looks for its owner. Looking through every entry for it made a save of four times the things take
    /// fourteen times as long, so what is counted is how many keys are compared, and never the time.
    /// </summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ManyAggregates_AreFoundWithoutComparingEachPartWithAllOfThem(bool areStored)
    {
        const int Few = 100;
        const int Many = 4 * Few;

        var few = ComparisonsOf(Few, areStored);
        var many = ComparisonsOf(Many, areStored);

        await Assert.That(many).IsLessThanOrEqualTo(5 * Math.Max(few, Few));
    }

    [Test]
    public async Task Entities_AreComparedOnce()
    {
        using var context = NewContext();
        Store(context, StallWithTrays(1));
        var compared = 0;
        context.ChangeTracker.DetectingAllChanges += (_, _) => compared++;

        Prepare(context);

        await Assert.That(compared).IsEqualTo(1);
    }

    [Test]
    public async Task Entities_AreNotComparedAgain_WhenTheUnitOfWorkDidIt()
    {
        using var context = NewContext();
        Store(context, StallWithTrays(1));
        var compared = 0;
        context.ChangeTracker.DetectingAllChanges += (_, _) => compared++;

        using (new ComparedOnce([context]))
            Prepare(context);

        await Assert.That(compared).IsEqualTo(1);
    }

    /// <summary>EF Core has a setting for it, and whoever loads many rows may turn it off: what they change is saved all the same.</summary>
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Change_IsSeen_WhenEfCoreWasToldNotToLookForIt(bool isUnitOfWork)
    {
        using var context = NewContext();
        var stall = StallWithTrays(1);
        Store(context, stall);

        context.ChangeTracker.AutoDetectChangesEnabled = false;
        stall.Memo = "closed";
        using (isUnitOfWork ? new ComparedOnce([context]) : null)
            Prepare(context);

        await Assert.That(context.Entry(stall).Property(one => one.Memo).IsModified).IsTrue();
        await Assert.That(stall.Version).IsEqualTo(2);
        await Assert.That(context.ChangeTracker.AutoDetectChangesEnabled).IsFalse();
    }

    /// <summary>A handler may go on with the same contexts after a unit of work that failed.</summary>
    [Test]
    public async Task ContextThatCannotBeCompared_LeavesTheOthersAsTheyWere()
    {
        using var context = NewContext();
        using var broken = NewContext();
        broken.ChangeTracker.DetectingAllChanges += (_, _) => throw new InvalidOperationException("broken");

        await Assert.That(() => new ComparedOnce([context, broken])).Throws<InvalidOperationException>();

        await Assert.That(context.ChangeTracker.AutoDetectChangesEnabled).IsTrue();
        await Assert.That(context.IsCompared).IsFalse();
    }

    /// <summary>The model does not know the property, so nothing but reading it tells that it changed.</summary>
    [Test]
    public async Task PersonalValue_ThatIsTheOnlyChange_IsEncryptedAgain_AndMovesTheVersion()
    {
        using var context = NewContext();
        var stall = StallWithTrays(1);
        stall.Keeper = new("Ana");
        Store(context, stall);
        var before = CiphertextOf(context, stall);

        stall.Keeper = new("Bea");
        Prepare(context);

        await Assert.That(CiphertextOf(context, stall)).IsNotNull().And.IsNotEqualTo(before);
        await Assert.That(stall.Version).IsEqualTo(2);
    }

    [Test]
    public async Task PersonalValue_ThatStaysTheSame_IsNotEncryptedAgain()
    {
        using var context = NewContext();
        var stall = StallWithTrays(1);
        stall.Keeper = new("Ana");
        Store(context, stall);
        var before = CiphertextOf(context, stall);

        stall.Trays[0].Items[0].Weight = 5;
        Prepare(context);

        await Assert.That(CiphertextOf(context, stall)).IsEqualTo(before);
    }

    [Test]
    public async Task PersonalValue_ThatIsTakenAway_LeavesNoCiphertext()
    {
        using var context = NewContext();
        var stall = StallWithTrays(1);
        stall.Keeper = new("Ana");
        Store(context, stall);

        stall.Keeper = null;
        Prepare(context);

        await Assert.That(CiphertextOf(context, stall)).IsNull();
        await Assert.That(stall.Version).IsEqualTo(2);
    }

    /// <summary>No key opens this ciphertext, so whoever tried to would fail.</summary>
    [Test]
    public async Task PersonalValue_ThatWasOpenedWhenItWasLoaded_IsNotOpenedAgain()
    {
        const string Unreadable = "gone:value";
        using var context = NewContext();
        var stall = StallWithTrays(1);
        stall.Keeper = new("Ana");
        Store(context, stall);
        context.Entry(stall).Property(ShadowProperties.Protected(nameof(Stall.Keeper))).CurrentValue = Unreadable;
        context.ChangeTracker.AcceptAllChanges();

        await Assert.That(() => Prepare(context)).Throws<CryptographicException>();

        context.Opened.Remember(stall, nameof(Stall.Keeper), Unreadable, "Ana");
        Prepare(context);

        await Assert.That(CiphertextOf(context, stall)).IsEqualTo(Unreadable);
        await Assert.That(stall.Version).IsEqualTo(1);
    }

    [Test]
    [Arguments(QueryTrackingBehavior.TrackAll, true)]
    [Arguments(QueryTrackingBehavior.NoTracking, false)]
    public async Task PersonalValue_IsRememberedWhenItIsLoaded_IfItCanBeSaved(
        QueryTrackingBehavior tracking,
        bool isRemembered
    )
    {
        using var context = NewContext();
        var stored = StallWithTrays(1);
        stored.Keeper = new("Ana");
        Store(context, stored);
        var ciphertext = CiphertextOf(context, stored)!;

        Stall loaded = new(stored.Id);
        new PersonalMaterializationInterceptor().InitializedInstance(RowOf(context, stored, tracking), loaded);

        await Assert.That(loaded.Keeper).IsEqualTo(stored.Keeper);
        await Assert.That(context.Opened.Gave(loaded, nameof(Stall.Keeper), ciphertext, "Ana")).IsEqualTo(isRemembered);
    }

    /// <summary>A ciphertext opens only in the row it was written for. In another one nobody could ever read it again.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task PersonalValue_ThatIsMovedToAnotherRow_IsNotSaved(bool isNewRow)
    {
        using var context = NewContext();
        Kiosk kiosk = new(new(1)) { Keeper = new("Ana") };
        context.Add(kiosk);
        Prepare(context);
        context.ChangeTracker.AcceptAllChanges();
        var entry = context.Entry(kiosk);
        var stored = (string?)entry.Property(ShadowProperties.Protected(nameof(Kiosk.Keeper))).CurrentValue;
        context.Opened.Remember(kiosk, nameof(Kiosk.Keeper), stored!, "Ana");

        if (isNewRow)
        {
            entry.State = EntityState.Added;
            entry.Property(one => one.Id).CurrentValue = new(77);
        }
        else
            entry.Property(ShadowProperties.TenantId).CurrentValue = Guid.CreateVersion7();

        await Assert.That(() => Prepare(context)).Throws<CryptographicException>();
    }

    /// <summary>Its parts point to it with its tenant, so that is part of a key, and EF Core changes no key.</summary>
    [Test]
    public async Task WhatHasParts_NeverGoesToAnotherTenant()
    {
        using var context = NewContext();
        Stall stall = new(new(1));
        Store(context, stall);

        var move = () =>
        {
            context.Entry(stall).Property(ShadowProperties.TenantId).CurrentValue = Guid.CreateVersion7();
            Prepare(context);
        };

        await Assert.That(move).Throws<InvalidOperationException>();
    }

    /// <summary>A part that leaves takes its key with it, and the tenant is in that key.</summary>
    [Test]
    public async Task PartThatIsTakenOut_IsDeleted()
    {
        using var context = NewContext();
        var stall = StallWithTrays(1);
        Store(context, stall);
        var tray = stall.Trays[0];

        stall.Trays.Remove(tray);
        context.ChangeTracker.DetectChanges();

        await Assert.That(context.Entry(stall).Collection(one => one.Trays).CurrentValue!).Count().IsEqualTo(1);
        await Assert
            .That(context.ChangeTracker.Entries<Tray>().Count(entry => entry.State == EntityState.Deleted))
            .IsEqualTo(1);
        await Assert.That(() => Prepare(context)).ThrowsNothing();
    }

    [Test]
    public async Task PartInThePlaceOfAnother_WithItsKey_IsSaved()
    {
        using var context = NewContext();
        var stall = StallWithTrays(1);
        Store(context, stall);

        stall.Trays.Clear();
        stall.Trays.Add(new() { Code = 1 });
        context.ChangeTracker.DetectChanges();

        await Assert.That(() => Prepare(context)).ThrowsNothing();
        await Assert
            .That(
                context
                    .ChangeTracker.Entries<Tray>()
                    .Where(entry => entry.State != EntityState.Deleted)
                    .Select(entry => (Guid)entry.Property(ShadowProperties.TenantId).CurrentValue!)
                    .Distinct()
                    .Count()
            )
            .IsEqualTo(1);
    }

    /// <summary>
    /// The caller read the kiosk at its version 2. Its awning is at its version 1, and may change with it.
    /// </summary>
    [Test]
    [Arguments(2, true, true, false)]
    [Arguments(1, true, true, true)]
    [Arguments(2, true, false, false)]
    [Arguments(2, false, true, false)]
    [Arguments(1, false, true, true)]
    [Arguments(2, false, false, false)]
    [Arguments(1, false, false, true)]
    public async Task VersionTheCallerSends_IsOfTheAggregateThatTheCommandNames(
        long version,
        bool changesTheKiosk,
        bool changesItsAwning,
        bool isStale
    )
    {
        using var context = NewContext(version, typeof(MoveKiosk));
        Kiosk kiosk = new(new(1));
        Awning awning = new(new(1));
        context.AddRange(kiosk, awning);
        context.Entry(kiosk).Property(one => one.Version).CurrentValue = 2;
        context.Entry(awning).Property(one => one.Version).CurrentValue = 1;
        context.ChangeTracker.AcceptAllChanges();
        context.Entry(kiosk).Property(ShadowProperties.TenantId).IsModified = false;

        if (changesTheKiosk)
            kiosk.Keeper = new("Ana");

        if (changesItsAwning)
            awning.Width = 3;

        if (isStale)
            await Assert.That(() => Prepare(context)).Throws<VersionMismatchException>();
        else
            await Assert.That(() => Prepare(context)).ThrowsNothing();
    }

    [Test]
    public async Task CommandThatNamesAnAggregateItNeverReads_ChangesNothingElse()
    {
        using var context = NewContext(expectedVersion: 1, typeof(MoveKiosk));
        Awning awning = new(new(1));
        context.Add(awning);
        context.ChangeTracker.AcceptAllChanges();

        await Assert.That(() => Prepare(context)).ThrowsNothing();
        awning.Width = 3;

        await Assert.That(() => Prepare(context)).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task WhatDependsOnTheTypeAlone_IsWorkedOutOnce()
    {
        using var context = NewContext();
        var type = context.Model.FindEntityType(typeof(Stall))!;

        await Assert.That(SavePlan.Of(type)).IsSameReferenceAs(SavePlan.Of(type));
        await Assert.That(AuditPlan.Of(type)).IsSameReferenceAs(AuditPlan.Of(type));
    }

    /// <summary>What EF Core gives when it reads the row of an entity.</summary>
    private static MaterializationInterceptionData RowOf(
        StallDbContext context,
        Stall stall,
        QueryTrackingBehavior tracking
    )
    {
        var entry = context.Entry(stall);
        Dictionary<IPropertyBase, (object, Func<MaterializationContext, object?>)> values = [];
        foreach (var property in entry.Metadata.GetProperties())
        {
            var value = entry.Property(property).CurrentValue;
            object typed = value is Guid id
                ? (Func<MaterializationContext, Guid>)(_ => id)
                : (Func<MaterializationContext, string?>)(_ => value as string);
            values[property] = (typed, _ => value);
        }

#pragma warning disable EF1001 // Only EF Core makes one of these, and it needs a database to do it.
        return new(new(ValueBuffer.Empty, context), entry.Metadata, tracking, values);
#pragma warning restore EF1001
    }

    private static Stall StallWithTrays(int id)
    {
        Stall stall = new(new(id));
        for (var tray = 1; tray <= 2; tray++)
            stall.Trays.Add(new() { Code = tray, Items = [new() { Number = 1, Weight = 1 }] });

        return stall;
    }

    /// <summary>How many times a save compares the id of an aggregate with another.</summary>
    private static int ComparisonsOf(int aggregates, bool areStored)
    {
        using var context = NewContext();
        Stall[] stalls = [.. Enumerable.Range(1, aggregates).Select(StallWithTrays)];
        if (areStored)
        {
            Store(context, stalls);
            foreach (var stall in stalls)
                stall.Trays[1].Items[0].Weight++;
        }
        else
            context.AddRange(stalls);

        using var compared = new ComparedOnce([context]);
        var before = StallId.Comparisons;
        Prepare(context);
        return StallId.Comparisons - before;
    }

    private static string? CiphertextOf(StallDbContext context, Stall stall) =>
        (string?)context.Entry(stall).Property(ShadowProperties.Protected(nameof(Stall.Keeper))).CurrentValue;

    private static void Store(StallDbContext context, params Stall[] stalls)
    {
        context.AddRange(stalls);
        Prepare(context);
        context.ChangeTracker.AcceptAllChanges();
    }

    private static void Prepare(StallDbContext context) =>
        new ModuleSaveInterceptor().SavingChanges(new(null!, null!, context), default);

    private static StallDbContext NewContext(long? expectedVersion = null, Type? command = null)
    {
        PersonalDataOptions keys = new()
        {
            CurrentKeyId = "k1",
            LookupKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        };
        keys.Keys["k1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var services = new ServiceCollection()
            .AddSingleton<ICurrentPrincipal>(new Keeper())
            .AddSingleton<AuditTrail>()
            .AddSingleton<ITriggerContext>(new SpanishWork { ExpectedVersion = expectedVersion, Message = command })
            .AddSingleton(new PersonalDataProtector(Options.Create(keys)))
            .BuildServiceProvider();
        return new(services);
    }

    /// <summary>An id that knows how many times the thread that asks compared one with another.</summary>
    [StructLayout(LayoutKind.Auto)]
    internal readonly struct StallId(int value) : IValueObject<int>, IEquatable<StallId>
    {
        [ThreadStatic]
        private static int comparisons;

        public static int Comparisons => comparisons;

        public int Value { get; } = value;

        public static bool operator ==(StallId left, StallId right) => left.Equals(right);

        public static bool operator !=(StallId left, StallId right) => !left.Equals(right);

        public bool Equals(StallId other)
        {
            comparisons++;
            return Value == other.Value;
        }

        public override bool Equals(object? obj) => obj is StallId other && Equals(other);

        public override int GetHashCode() => Value;
    }

    [Personal]
    internal sealed record KeeperName(string Value) : IValueObject<string>
    {
        public static KeeperName FromStorage(string value) => new(value);
    }

    internal sealed class Stall(StallId id) : AggregateRoot<StallId>(id)
    {
        public KeeperName? Keeper { get; set; }

        public string? Memo { get; set; }

        public Sign? Sign { get; set; }

        public List<Tray> Trays { get; } = [];
    }

    /// <summary>It keeps something of a person, and has no parts.</summary>
    internal sealed class Kiosk(StallId id) : AggregateRoot<StallId>(id)
    {
        public KeeperName? Keeper { get; set; }
    }

    internal sealed class Sign
    {
        public int Width { get; set; }
    }

    internal sealed class Tray
    {
        public int Code { get; set; }

        public List<Item> Items { get; set; } = [];
    }

    internal sealed class Item
    {
        public int Number { get; set; }

        public int Weight { get; set; }
    }

    [VersionOf<Kiosk>]
    internal sealed class MoveKiosk;

    /// <summary>It is put up with the kiosk, and has a version of its own.</summary>
    internal sealed class Awning(StallId id) : AggregateRoot<StallId>(id)
    {
        public int Width { get; set; }
    }

    internal sealed class AwningConfiguration : IEntityTypeConfiguration<Awning>
    {
        public void Configure(EntityTypeBuilder<Awning> builder) => builder.HasKey(awning => awning.Id);
    }

    internal sealed class KioskConfiguration : IEntityTypeConfiguration<Kiosk>
    {
        public void Configure(EntityTypeBuilder<Kiosk> builder) => builder.HasKey(kiosk => kiosk.Id);
    }

    internal sealed class StallConfiguration : IEntityTypeConfiguration<Stall>
    {
        public void Configure(EntityTypeBuilder<Stall> builder)
        {
            builder.HasKey(stall => stall.Id);
            builder.OwnsOne(stall => stall.Sign);
            builder.OwnsMany(
                stall => stall.Trays,
                tray =>
                {
                    tray.WithOwner().HasForeignKey("StallId");
                    tray.HasKey("StallId", nameof(Tray.Code));
                    tray.OwnsMany(
                        one => one.Items,
                        item =>
                        {
                            item.WithOwner().HasForeignKey("StallId", "TrayCode");
                            item.HasKey("StallId", "TrayCode", nameof(Item.Number));
                        }
                    );
                }
            );
        }
    }

    private sealed class Keeper : ICurrentPrincipal
    {
        public PrincipalKind Kind => PrincipalKind.User;

        public Actor Actor => throw new NotSupportedException();

        public string? SubjectId => "user-1";

        public string? SessionId => null;

        public DateTimeOffset? ProvenAt => null;

        public TenantId? TenantId { get; } = new(Guid.CreateVersion7());
    }

    private sealed class StallDbContext(IServiceProvider services)
        : ModuleDbContext(
            new DbContextOptionsBuilder<StallDbContext>()
                .UseNpgsql("Host=unused")
                .UseApplicationServiceProvider(services)
                .Options,
            "platform"
        );
}
