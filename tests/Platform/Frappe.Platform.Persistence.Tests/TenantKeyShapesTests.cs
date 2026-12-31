using Frappe.Platform.Persistence.Internal.Conventions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>
/// Giving a key its tenant leaves everything else of the model as its configuration wrote it. The model is built to the
/// end, with the conventions of the provider and the checks EF Core does before it is used.
/// </summary>
public sealed class TenantKeyShapesTests
{
    [Test]
    public async Task PartWithNoKeyOfItsOwn_KeepsTheKeyEfCoreGaveIt()
    {
        var model = Built(builder => builder.Entity<Depot>().OwnsMany(depot => depot.Shelves));

        await Assert.That(PrimaryKeyOf(model, typeof(Shelf))).IsEqualTo("DepotId,Id");
    }

    /// <summary>
    /// EF Core gives the types by name, so an owner whose name comes first has its key changed before its parts.
    /// </summary>
    [Test]
    public async Task PartOfAPart_WithNoKeysOfTheirOwn_IsBuilt_WhateverTheirNames()
    {
        var ownerFirst = Built(builder =>
            builder
                .Entity<Warehouse>()
                .OwnsMany(warehouse => warehouse.Aisles, aisle => aisle.OwnsMany(one => one.Racks))
        );
        var partFirst = Built(builder =>
            builder.Entity<Truck>().OwnsMany(truck => truck.Pallets, pallet => pallet.OwnsMany(one => one.Boxes))
        );

        await Assert.That(KeysOf(ownerFirst)).IsEqualTo("TenantId,TenantId");
        await Assert.That(KeysOf(partFirst)).IsEqualTo("TenantId,TenantId");

        static string KeysOf(IModel model) =>
            Names(
                model.GetEntityTypes().SelectMany(entity => entity.GetForeignKeys()).Select(key => key.Properties[0])
            );
    }

    [Test]
    public async Task PartsKeptAsJson_AreBuilt()
    {
        var model = Built(builder => builder.Entity<Depot>().OwnsMany(depot => depot.Shelves, shelf => shelf.ToJson()));

        await Assert.That(model.GetEntityTypes().Single(entity => entity.IsOwned()).IsMappedToJson()).IsTrue();
    }

    /// <summary>A value that is unique by itself says to a tenant that another one has it.</summary>
    [Test]
    public async Task KeyPointedTo_ThatIsNotTheId_IsUniqueOnlyInItsTenant()
    {
        var model = Built(builder =>
        {
            builder.Entity<Dock>();
            builder
                .Entity<Visit>()
                .HasOne<Dock>()
                .WithMany()
                .HasForeignKey(visit => visit.DockCode)
                .HasPrincipalKey(dock => dock.Code);
        });

        var dock = model.GetEntityTypes().Single(entity => entity.ClrType == typeof(Dock));
        await Assert
            .That(dock.GetKeys().Where(key => !key.IsPrimaryKey()).Select(key => Names(key.Properties)).ToArray())
            .IsEquivalentTo(["TenantId,Code"]);
    }

    /// <summary>
    /// The database would empty the tenant of the row with the rest of its key, and refuse the delete.
    /// </summary>
    [Test]
    public async Task KeyThatIsEmptiedByTheDatabase_IsRefused()
    {
        var act = () =>
            Built(builder =>
                builder
                    .Entity<Guest>()
                    .HasOne<Dock>()
                    .WithMany()
                    .HasForeignKey(guest => guest.DockId)
                    .OnDelete(DeleteBehavior.SetNull)
            );

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains("Guest points to Dock").And.Contains("ClientSetNull");
    }

    /// <summary>
    /// What is in the row of its owner has only a copy of the tenant, which row-level security does not look at.
    /// </summary>
    [Test]
    public async Task PartsOfAPartKeptInTheRowOfItsOwner_AreRefused()
    {
        var act = () =>
            Built(builder =>
                builder.Entity<Shop>().OwnsOne(shop => shop.Hours, hours => hours.OwnsMany(one => one.Shifts))
            );

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains("Shift points to Hours").And.Contains("give Hours a table");
    }

    private static string PrimaryKeyOf(IModel model, Type part) =>
        Names(model.GetEntityTypes().Single(entity => entity.ClrType == part).FindPrimaryKey()!.Properties);

    private static string Names(IEnumerable<IReadOnlyProperty> properties) =>
        string.Join(',', properties.Select(property => property.Name));

    private static IModel Built(Action<ModelBuilder> configure)
    {
        using var context = new DepotsDbContext();
        ModelBuilder builder = new(context.GetService<IConventionSetBuilder>().CreateConventionSet());
        configure(builder);
        ModelConventions.Apply(builder, context);
        return context
            .GetService<IModelRuntimeInitializer>()
            .Initialize(
                builder.FinalizeModel(),
                designTime: true,
                context.GetService<IDiagnosticsLogger<DbLoggerCategory.Model.Validation>>()
            );
    }

    private sealed class DepotsDbContext()
        : ModuleDbContext(
            new DbContextOptionsBuilder().UseNpgsql("Host=unused").UseSnakeCaseNamingConvention().Options,
            "depots"
        );

    private sealed class Depot
    {
        public Guid Id { get; init; }

        public IList<Shelf> Shelves { get; init; } = [];
    }

    private sealed class Shelf
    {
        public int Width { get; init; }
    }

    private sealed class Warehouse
    {
        public Guid Id { get; init; }

        public IList<Aisle> Aisles { get; init; } = [];
    }

    private sealed class Aisle
    {
        public IList<Rack> Racks { get; init; } = [];
    }

    private sealed class Rack
    {
        public int Width { get; init; }
    }

    private sealed class Truck
    {
        public Guid Id { get; init; }

        public IList<Pallet> Pallets { get; init; } = [];
    }

    private sealed class Pallet
    {
        public IList<Box> Boxes { get; init; } = [];
    }

    private sealed class Box
    {
        public int Weight { get; init; }
    }

    private sealed class Dock
    {
        public Guid Id { get; init; }

        public string Code { get; init; } = string.Empty;
    }

    private sealed class Guest
    {
        public Guid Id { get; init; }

        public Guid? DockId { get; init; }
    }

    private sealed class Shop
    {
        public Guid Id { get; init; }

        public Hours? Hours { get; init; }
    }

    private sealed class Hours
    {
        public int Version { get; init; }

        public IList<Shift> Shifts { get; init; } = [];
    }

    private sealed class Shift
    {
        public Guid Id { get; init; }
    }

    private sealed class Visit
    {
        public Guid Id { get; init; }

        public string DockCode { get; init; } = string.Empty;
    }
}
