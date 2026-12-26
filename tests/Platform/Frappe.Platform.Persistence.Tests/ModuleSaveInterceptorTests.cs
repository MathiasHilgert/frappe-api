using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal;
using Frappe.Platform.Persistence.Internal.Audit;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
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

    /// <summary>Whoever turned it off compared them already, as the unit of work does.</summary>
    [Test]
    public async Task Entities_AreNotComparedAgain_WhenWhoeverSavesDidIt()
    {
        using var context = NewContext();
        Store(context, StallWithTrays(1));
        var compared = 0;
        context.ChangeTracker.DetectingAllChanges += (_, _) => compared++;

        context.ChangeTracker.AutoDetectChangesEnabled = false;
        Prepare(context);

        await Assert.That(compared).IsEqualTo(0);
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

        context.ChangeTracker.DetectChanges();
        context.ChangeTracker.AutoDetectChangesEnabled = false;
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

    private static StallDbContext NewContext()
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

        public Sign? Sign { get; set; }

        public List<Tray> Trays { get; } = [];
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
