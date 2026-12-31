using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Conventions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Conventions;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>A table belongs to the tenant unless its configuration says that it is global.</summary>
public sealed class GlobalTableConventionTests
{
    private const string Tenant = "TenantId";

    [Test]
    public async Task Entity_ThatSaysNothing_BelongsToTheTenant()
    {
        var entity = Model(model => model.Entity<Visit>().HasIndex(visit => visit.PlaceId).IsUnique()).Single();

        await Assert.That(entity.GetGlobalAccess()).IsNull();
        await Assert.That(entity.FindProperty(Tenant)).IsNotNull();
        await Assert.That(entity.GetDeclaredQueryFilters()).IsNotEmpty();
        await Assert.That(IndexOf(entity)).IsEqualTo("TenantId,PlaceId");
    }

    [Test]
    [Arguments(GlobalAccess.ReadOnly)]
    [Arguments(GlobalAccess.ReadWrite)]
    [Arguments(GlobalAccess.Private)]
    public async Task GlobalEntity_HasNoTenant_NoFilter_AndItsUniqueIndexAsWritten(GlobalAccess access)
    {
        var entity = Model(model => model.Entity<Visit>().IsGlobal(access).HasIndex(visit => visit.PlaceId).IsUnique())
            .Single();

        await Assert.That(entity.GetGlobalAccess()).IsEqualTo(access);
        await Assert.That(entity.FindProperty(Tenant)).IsNull();
        await Assert.That(entity.GetDeclaredQueryFilters()).IsEmpty();
        await Assert.That(IndexOf(entity)).IsEqualTo("PlaceId");
    }

    [Test]
    public async Task WhatAGlobalEntityOwns_IsGlobalToo()
    {
        var entities = Model(model =>
            model.Entity<Place>().IsGlobal(GlobalAccess.ReadOnly).OwnsMany(place => place.Aliases)
        );

        var owned = entities.Single(entity => entity.IsOwned());

        await Assert.That(owned.GetGlobalAccess()).IsEqualTo(GlobalAccess.ReadOnly);
        await Assert.That(owned.FindProperty(Tenant)).IsNull();
    }

    [Test]
    public async Task TenantEntity_MayPointToAGlobalOne()
    {
        var entities = Model(model =>
        {
            model.Entity<Place>().IsGlobal(GlobalAccess.ReadOnly).Ignore(place => place.Aliases);
            model.Entity<Visit>().HasOne<Place>().WithMany().HasForeignKey(visit => visit.PlaceId);
        });

        var visit = entities.Single(entity => entity.ClrType == typeof(Visit));
        await Assert.That(visit.FindProperty(Tenant)).IsNotNull();

        // Deleting the global row never deletes what tenants hold: the database would not ask whose rows they are.
        await Assert.That(visit.GetForeignKeys().Single().DeleteBehavior).IsEqualTo(DeleteBehavior.Restrict);
    }

    [Test]
    public async Task TenantEntity_PointsToAnotherOfItsTenant_WithTheTenantInTheKey()
    {
        var entities = Model(model =>
        {
            model.Entity<Place>().OwnsMany(place => place.Aliases);
            model.Entity<Visit>().HasOne<Place>().WithMany().HasForeignKey(visit => visit.PlaceId);
        });

        var keys = entities.SelectMany(entity => entity.GetForeignKeys()).ToList();
        await Assert.That(keys).Count().IsEqualTo(2);
        await Assert
            .That(keys.TrueForAll(key => string.Equals(key.Properties[0].Name, Tenant, StringComparison.Ordinal)))
            .IsTrue();
        await Assert
            .That(keys.Select(key => string.Join(',', key.PrincipalKey.Properties.Select(property => property.Name))))
            .IsEquivalentTo(["TenantId,Id", "TenantId,Id"]);
    }

    [Test]
    public async Task ReadOnlyGlobalEntity_ThatPointsToAWritableOne_IsNeverDeletedWithIt()
    {
        var entities = Model(model =>
        {
            model.Entity<Place>().IsGlobal(GlobalAccess.ReadWrite).Ignore(place => place.Aliases);
            model
                .Entity<Visit>()
                .IsGlobal(GlobalAccess.ReadOnly)
                .HasOne<Place>()
                .WithMany()
                .HasForeignKey(visit => visit.PlaceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // The application may delete the writable row, and a cascade would then write the table it may only read.
        var visit = entities.Single(entity => entity.ClrType == typeof(Visit));
        await Assert.That(visit.GetForeignKeys().Single().DeleteBehavior).IsEqualTo(DeleteBehavior.Restrict);
    }

    [Test]
    [Arguments(GlobalAccess.ReadOnly, GlobalAccess.ReadOnly)]
    [Arguments(GlobalAccess.ReadWrite, GlobalAccess.ReadWrite)]
    [Arguments(GlobalAccess.ReadWrite, GlobalAccess.ReadOnly)]
    public async Task GlobalEntity_ThatNoCascadeCouldWriteAgainstItsRights_KeepsItsDeleteBehavior(
        GlobalAccess dependent,
        GlobalAccess principal
    )
    {
        var entities = Model(model =>
        {
            model.Entity<Place>().IsGlobal(principal).Ignore(place => place.Aliases);
            model
                .Entity<Visit>()
                .IsGlobal(dependent)
                .HasOne<Place>()
                .WithMany()
                .HasForeignKey(visit => visit.PlaceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        var visit = entities.Single(entity => entity.ClrType == typeof(Visit));
        await Assert.That(visit.GetForeignKeys().Single().DeleteBehavior).IsEqualTo(DeleteBehavior.Cascade);
    }

    [Test]
    public async Task GlobalEntity_ThatSharesATableWithATenant_IsRefused()
    {
        var act = () =>
            Model(model =>
            {
                model.Entity<Place>().ToTable("places").IsGlobal(GlobalAccess.ReadOnly).Ignore(place => place.Aliases);
                model.Entity<Visit>().ToTable("places");
            });

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains("'places'");
    }

    [Test]
    [Arguments("guests", true)]
    [Arguments("companions", false)]
    public async Task TwoPersonalValuesOfOneName_AreRefused_InOneTable(string table, bool refused)
    {
        var act = () =>
            Model(model =>
            {
                model.Ignore<Email>();
                model
                    .Entity<Guest>()
                    .IsGlobal(GlobalAccess.Private)
                    .ToTable("guests")
                    .OwnsOne(guest => guest.Companion, companion => companion.ToTable(table));
            });

        if (!refused)
        {
            await Assert.That(act().Count).IsEqualTo(2);
            return;
        }

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains("Companion.Email and Guest.Email");
    }

    [Test]
    public async Task GlobalEntity_ThatInherits_IsRefused()
    {
        var act = () =>
            Model(model =>
            {
                model.Entity<Visit>();
                model.Entity<GuidedVisit>().HasBaseType<Visit>().IsGlobal(GlobalAccess.ReadWrite);
            });

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains(nameof(GuidedVisit)).And.Contains("inherits");
    }

    [Test]
    public async Task GlobalEntity_WithATenantOfItsOwn_IsRefused()
    {
        var act = () => Model(model => model.Entity<Visit>().IsGlobal(GlobalAccess.ReadWrite).Property<Guid>(Tenant));

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains(Tenant);
    }

    [Test]
    public async Task GlobalEntity_ThatPointsToATenantOne_IsRefused()
    {
        var act = () =>
            Model(model =>
            {
                model.Entity<Place>().Ignore(place => place.Aliases);
                model
                    .Entity<Visit>()
                    .IsGlobal(GlobalAccess.ReadWrite)
                    .HasOne<Place>()
                    .WithMany()
                    .HasForeignKey(visit => visit.PlaceId);
            });

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains(nameof(Visit)).And.Contains(nameof(Place));
    }

    [Test]
    [Arguments(GlobalAccess.ReadOnly)]
    [Arguments(GlobalAccess.ReadWrite)]
    public async Task RowEveryoneReads_WithPersonalData_IsRefused(GlobalAccess access)
    {
        var act = () => Model(model => model.Entity<Person>().IsGlobal(access).Ignore(person => person.Email));

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains(nameof(Person)).And.Contains("personal");
    }

    [Test]
    public async Task PrivateEntity_KeepsPersonalData_WithNoTenant()
    {
        var entity = Model(model =>
            {
                model.Ignore<Email>();
                model.Entity<Person>().IsGlobal(GlobalAccess.Private).HasPersonalLookup(person => person.Email);
            })
            .Single();

        await Assert.That(entity.FindProperty(Tenant)).IsNull();
        await Assert.That(entity.GetDeclaredQueryFilters()).IsEmpty();
        await Assert.That(entity.FindProperty("EmailProtected")).IsNotNull();
        await Assert.That(IndexOf(entity)).IsEqualTo("EmailLookup");
        await Assert.That(entity.GetIndexes().Single().IsUnique).IsFalse();
    }

    [Test]
    [Arguments(null, "TenantId,EmailLookup")]
    [Arguments(GlobalAccess.Private, "EmailLookup")]
    public async Task UniquePersonalLookup_IsUnique_InItsTenant_OrInTheWholePlatform(
        GlobalAccess? access,
        string expected
    )
    {
        var entity = Model(model =>
            {
                model.Ignore<Email>();
                var person = model.Entity<Person>();
                if (access is { } global)
                    person.IsGlobal(global);

                person.HasPersonalLookup(one => one.Email, isUnique: true);
            })
            .Single();

        await Assert.That(IndexOf(entity)).IsEqualTo(expected);
        await Assert.That(entity.GetIndexes().Single().IsUnique).IsTrue();
    }

    [Test]
    public async Task PersonalLookup_OfWhatIsNotPersonal_IsRefused()
    {
        var act = () => Model(model => model.Entity<Visit>().HasPersonalLookup(visit => visit.PlaceId, isUnique: true));

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains("Visit.PlaceId").And.Contains("[Personal]");
    }

    [Test]
    public async Task PersonalLookup_OfAPropertyOfSomethingElse_IsRefused()
    {
        var act = () => Model(model => model.Entity<Person>().HasPersonalLookup(person => person.Email!.Value));

        await Assert.That(act).Throws<ArgumentException>();
    }

    [Test]
    [Arguments(GlobalAccess.ReadOnly)]
    [Arguments(GlobalAccess.ReadWrite)]
    public async Task RowEveryoneReads_ThatPointsToAPrivateOne_IsRefused(GlobalAccess access)
    {
        var act = () =>
            Model(model =>
            {
                model.Entity<Place>().IsGlobal(GlobalAccess.Private).Ignore(place => place.Aliases);
                model.Entity<Visit>().IsGlobal(access).HasOne<Place>().WithMany().HasForeignKey(visit => visit.PlaceId);
            });

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains(nameof(Visit)).And.Contains("private");
    }

    [Test]
    public async Task PrivateEntity_MayPointToAnyOtherOfNoTenant()
    {
        var entities = Model(model =>
        {
            model.Entity<Place>().IsGlobal(GlobalAccess.ReadOnly).Ignore(place => place.Aliases);
            model
                .Entity<Visit>()
                .IsGlobal(GlobalAccess.Private)
                .HasOne<Place>()
                .WithMany()
                .HasForeignKey(visit => visit.PlaceId);
        });

        await Assert
            .That(entities.Single(entity => entity.ClrType == typeof(Visit)).GetForeignKeys().Count())
            .IsEqualTo(1);
    }

    [Test]
    public async Task GlobalSaga_IsRefused()
    {
        var act = () => Model(model => model.Entity<Tour>().IsGlobal(GlobalAccess.ReadWrite));

        var exception = await Assert.That(act).Throws<InvalidOperationException>();
        await Assert.That(exception!.Message).Contains("is global and is a saga");
    }

    private static string IndexOf(IMutableEntityType entity) =>
        string.Join(',', entity.GetIndexes().Single().Properties.Select(property => property.Name));

    private static List<IMutableEntityType> Model(Action<ModelBuilder> configure)
    {
        var model = NpgsqlConventionSetBuilder.CreateModelBuilder();
        configure(model);
        using var context = new EmptyDbContext();
        ModelConventions.Apply(model, context);
        return [.. model.Model.GetEntityTypes()];
    }

    private sealed class EmptyDbContext()
        : ModuleDbContext(new DbContextOptionsBuilder().UseNpgsql("Host=unused").Options, "places");

    private sealed class Place
    {
        public Guid Id { get; init; }

        public IList<Alias> Aliases { get; init; } = [];
    }

    private sealed class Alias
    {
        public string Text { get; init; } = string.Empty;
    }

    private class Visit
    {
        public Guid Id { get; init; }

        public Guid PlaceId { get; init; }
    }

    private sealed class GuidedVisit : Visit;

    private sealed class Person
    {
        public Guid Id { get; init; }

        public Email? Email { get; init; }
    }

    private sealed class Guest
    {
        public Guid Id { get; init; }

        public Email? Email { get; init; }

        public Companion? Companion { get; init; }
    }

    private sealed class Companion
    {
        public Email? Email { get; init; }
    }

    private sealed class Tour : SagaState;

    [Personal]
    private sealed record Email(string Value) : IValueObject<string>
    {
        public static Email FromStorage(string value) => new(value);
    }
}
