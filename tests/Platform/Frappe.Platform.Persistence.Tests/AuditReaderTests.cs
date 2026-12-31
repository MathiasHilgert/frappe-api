using System.Collections;
using System.Text.Json;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>What a save is about to change, as the audit tells it. The change tracker needs no database.</summary>
public sealed class AuditReaderTests
{
    [Test]
    public async Task PartsOfParts_AreToldApart_ByTheWholeWayToThem()
    {
        using var context = new DepotDbContext();
        Depot depot = new(1);
        depot.Shelves.Add(new() { Code = 1, Boxes = [new() { Number = 1, Weight = 10 }] });
        depot.Shelves.Add(new() { Code = 2, Boxes = [new() { Number = 1, Weight = 20 }] });
        context.Add(depot);

        var weights = Fields(Read(context).Single())
            .Where(field => field.Is("shelves.boxes.weight"))
            .Select(field => $"{field.Part}={field.After}");

        await Assert.That(weights).IsEquivalentTo(["1/1=10", "2/1=20"]);
    }

    /// <summary>A date is a key here and a value there, and whoever looks for one finds both.</summary>
    [Test]
    public async Task PartKeyedByAMoment_IsToldAsItsValueIs()
    {
        using var context = new DepotDbContext();
        Depot depot = new(1);
        depot.Counts.Add(
            new()
            {
                Day = new(2026, 12, 29),
                Hour = new(21, 30),
                Seen = new(2026, 12, 29),
            }
        );
        context.Add(depot);

        var seen = Fields(Read(context).Single()).Single(field => field.Is("counts.seen"));

        await Assert.That(seen.Part).IsEqualTo("2026-12-29,21:30:00");
        await Assert.That(seen.After).IsEqualTo("2026-12-29");
    }

    [Test]
    public async Task PartWhoseAggregateIsNotLoaded_SaysWhichItIs()
    {
        using var context = new DepotDbContext();
        var pallet = new Pallet
        {
            Number = 7,
            DepotId = 1,
            Load = 1,
        };
        context.Attach(pallet);
        pallet.Load = 2;

        var target = Read(context).Single();

        await Assert.That(target.Type).IsEqualTo("platform.depot");
        await Assert.That(target.Id).IsEqualTo("1");
        await Assert.That(target.Change).IsEqualTo(AuditTarget.Changed);
        await Assert.That(target.Fields).IsEqualTo("""[{"code":"pallets.load","part":"7","before":1,"after":2}]""");
    }

    /// <summary>What a part hangs from is told by where it is, so a part that moves is told in both places.</summary>
    [Test]
    public async Task PartThatGoesToAnotherAggregate_IsAChangeOfBoth()
    {
        using var context = new DepotDbContext();
        var pallet = new Pallet
        {
            Number = 7,
            DepotId = 1,
            Load = 1,
        };
        context.Attach(pallet);
        pallet.DepotId = 2;
        pallet.Load = 3;

        var told = Read(context).Select(target => $"{target.Id} {target.Change} {target.Fields}");

        await Assert
            .That(told)
            .IsEquivalentTo([
                """1 changed [{"code":"pallets.number","part":"7","before":7},{"code":"pallets.load","part":"7","before":1}]""",
                """2 changed [{"code":"pallets.number","part":"7","after":7},{"code":"pallets.load","part":"7","after":3}]""",
            ]);
    }

    [Test]
    public async Task PartThatIsReplaced_IsOneChange()
    {
        using var context = new DepotDbContext();
        Depot depot = new(1) { Gate = new() { Width = 3 } };
        context.Attach(depot);
        depot.Gate = new() { Width = 4 };

        await Assert.That(Read(context).Single().Fields).IsEqualTo("""[{"code":"gate.width","before":3,"after":4}]""");
    }

    [Test]
    public async Task Name_IsCutWhereACharacterEnds()
    {
        using var context = new DepotDbContext();
        context.Add(new Depot(1) { Name = new(new string('a', 199) + "😀 and more") });

        await Assert.That(Read(context).Single().Name).IsEqualTo(new string('a', 199));
    }

    [Test]
    public async Task Name_ThatSomebodyTranslated_IsSaidInEnglish_OrAsItWasWritten()
    {
        using var context = new DepotDbContext();
        var spanish = Locale.Create("es").Value;
        var name = TranslatedText.Write(spanish, TranslatableText.Create("Norte").Value, TranslationMode.Manual);
        context.Add(new Yard(1) { Name = name });
        context.Add(
            new Yard(2)
            {
                Name = name.TranslateByHand(Locale.Create("en").Value, TranslatableText.Create("North").Value).Value,
            }
        );

        await Assert.That(Read(context).Select(target => target.Name!)).IsEquivalentTo(["Norte", "North"]);
    }

    [Test]
    [Arguments(500, false)]
    [Arguments(600, true)]
    public async Task Length_IsOfWhatIsWritten_AndALetterOfAnyLanguageIsOne(int letters, bool hides)
    {
        using var context = new DepotDbContext();
        context.Add(new Depot(1) { Name = new(new string('ñ', letters)) });

        var name = Fields(Read(context).Single()).Single(field => field.Is("name"));

        await Assert.That(name.Hidden).IsEqualTo(hides ? "long" : null);
        await Assert.That(name.After).IsEqualTo(hides ? null : new string('ñ', letters));
    }

    [Test]
    [Arguments(double.NaN, "NaN")]
    [Arguments(double.PositiveInfinity, "Infinity")]
    [Arguments(1.5, "1.5")]
    public async Task NumberThatIsNone_IsWrittenAsPostgreSqlWritesIt(double height, string written)
    {
        using var context = new DepotDbContext();
        context.Add(new Depot(1) { Height = height });

        await Assert.That(Fields(Read(context).Single()).Single(field => field.Is("height")).After).IsEqualTo(written);
    }

    [Test]
    public async Task WhatStaysTheSame_IsNotTold()
    {
        using var context = new DepotDbContext();
        Depot depot = new(1) { Height = 2 };
        context.Attach(depot);
        depot.Height = 3;
        depot.Height = 2;
        context.Entry(depot).Property(one => one.Height).IsModified = true;

        await Assert.That(Read(context)).IsEmpty();
    }

    [Test]
    public async Task ManyThings_AreReadInOnePass_AndNotOnceForEachOne()
    {
        using var context = new DepotDbContext();
        for (var one = 1; one <= 500; one++)
        {
            Depot depot = new(one);
            depot.Shelves.Add(new() { Code = 1 });
            context.Add(depot);
        }

        context.ChangeTracker.DetectChanges();
        Counted entries = new([.. context.ChangeTracker.Entries()]);
        var read = AuditReader.Read("platform", entries, new(entries));

        await Assert.That(read.Count).IsEqualTo(500);
        // Once to see what changed, and once to find each thing by its key.
        await Assert.That(entries.Seen).IsLessThanOrEqualTo(2 * entries.Count);
    }

    private static List<AuditTarget> Read(DepotDbContext context)
    {
        context.ChangeTracker.DetectChanges();
        List<EntityEntry> entries = [.. context.ChangeTracker.Entries()];
        return AuditReader.Read("platform", entries, new(entries));
    }

    private static List<Told> Fields(AuditTarget target)
    {
        using var read = JsonDocument.Parse(target.Fields!);
        return
        [
            .. read
                .RootElement.EnumerateArray()
                .Select(field => new Told(
                    field.GetProperty("code").GetString()!,
                    Text(field, "part"),
                    Text(field, "after"),
                    Text(field, "hidden")
                )),
        ];
    }

    private static string? Text(JsonElement field, string name) =>
        field.TryGetProperty(name, out var value) ? value.ToString() : null;

    internal sealed record DepotName(string Value) : IValueObject<string>
    {
        public static DepotName FromStorage(string value) => new(value);
    }

    internal sealed class Box
    {
        public int Number { get; set; }

        public int Weight { get; set; }
    }

    internal sealed class Shelf
    {
        public int Code { get; set; }

        public List<Box> Boxes { get; set; } = [];
    }

    internal sealed class Gate
    {
        public int Width { get; set; }
    }

    internal sealed class Count
    {
        public DateOnly Day { get; set; }

        public TimeOnly Hour { get; set; }

        public DateOnly Seen { get; set; }
    }

    internal sealed class Pallet
    {
        public int Number { get; set; }

        public int DepotId { get; set; }

        public int Load { get; set; }
    }

    internal sealed class Depot(int id) : AggregateRoot<int>(id)
    {
        public DepotName? Name { get; set; }

        public double Height { get; set; }

        public Gate? Gate { get; set; }

        public List<Shelf> Shelves { get; } = [];

        public List<Pallet> Pallets { get; } = [];

        public List<Count> Counts { get; } = [];
    }

    internal sealed class Yard(int id) : AggregateRoot<int>(id)
    {
        public TranslatedText? Name { get; set; }
    }

    internal sealed class YardConfiguration : IEntityTypeConfiguration<Yard>
    {
        public void Configure(EntityTypeBuilder<Yard> builder) => builder.HasKey(yard => yard.Id);
    }

    internal sealed class DepotConfiguration : IEntityTypeConfiguration<Depot>
    {
        public void Configure(EntityTypeBuilder<Depot> builder)
        {
            builder.HasKey(depot => depot.Id);
            builder.Property(depot => depot.Id).ValueGeneratedNever();
            builder.OwnsOne(depot => depot.Gate);
            builder.OwnsMany(depot => depot.Counts).HasKey("DepotId", nameof(Count.Day), nameof(Count.Hour));
            builder.OwnsMany(
                depot => depot.Shelves,
                shelf =>
                {
                    shelf.WithOwner().HasForeignKey("DepotId");
                    shelf.HasKey("DepotId", nameof(Shelf.Code));
                    shelf.Property(one => one.Code).ValueGeneratedNever();
                    shelf.OwnsMany(
                        one => one.Boxes,
                        box =>
                        {
                            box.WithOwner().HasForeignKey("DepotId", "ShelfCode");
                            box.HasKey("DepotId", "ShelfCode", nameof(Box.Number));
                            box.Property(one => one.Number).ValueGeneratedNever();
                        }
                    );
                }
            );
            builder.HasMany(depot => depot.Pallets).WithOne().HasForeignKey(pallet => pallet.DepotId);
        }
    }

    internal sealed class PalletConfiguration : IEntityTypeConfiguration<Pallet>
    {
        public void Configure(EntityTypeBuilder<Pallet> builder)
        {
            builder.HasKey(pallet => pallet.Number);
            builder.Property(pallet => pallet.Number).ValueGeneratedNever();
        }
    }

    /// <summary>A list that knows how many times somebody looked at one of its entries.</summary>
    private sealed class Counted(List<EntityEntry> entries) : IReadOnlyList<EntityEntry>
    {
        public int Seen { get; private set; }

        public int Count => entries.Count;

        public EntityEntry this[int index]
        {
            get
            {
                Seen++;
                return entries[index];
            }
        }

        public IEnumerator<EntityEntry> GetEnumerator()
        {
            foreach (var entry in entries)
            {
                Seen++;
                yield return entry;
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed record Told(string Code, string? Part, string? After, string? Hidden)
    {
        public bool Is(string code) => string.Equals(Code, code, StringComparison.Ordinal);
    }

    private sealed class DepotDbContext()
        : ModuleDbContext(new DbContextOptionsBuilder<DepotDbContext>().UseNpgsql("Host=unused").Options, "platform");
}
