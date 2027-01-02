using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Frappe.Platform.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.ArchitectureTests;

/// <summary>Rules over the EF Core model of every module, walked without a database.</summary>
public sealed class PersistenceModelTests
{
    private const string TenantColumn = "tenant_id";
    private const string TenantProperty = "TenantId";

    private const string Platform = "Frappe.Platform.";

    /// <summary>
    /// Every table that belongs to no tenant. A line here is a decision to show the same rows to every business or,
    /// when it is private, to keep what row-level security does not guard: review it as one.
    /// </summary>
    private static readonly string[] GlobalTables =
    [
        "audit.erasures: Private",
        "audit.purges: Private",
        "audit.verifications: Private",
        "branches.branch_types: ReadOnly",
        "branches.closing_reasons: ReadOnly",
        "branches.day_moments: ReadOnly",
        "branches.tag_groups: ReadOnly",
        "branches.tags: ReadOnly",
        "businesses.business_types: ReadOnly",
        "businesses.businesses: Private",
        "businesses.cards: Private",
        "businesses.creation_limits: Private",
        "businesses.creation_requests: Private",
        "businesses.owner_invitations: Private",
        "businesses.ownership_transfers: Private",
        "businesses.owners: Private",
        "geo.countries: ReadOnly",
        "geo.country_currencies: ReadOnly",
        "geo.country_time_zones: ReadOnly",
        "geo.currencies: ReadOnly",
        "geo.division_kinds: ReadOnly",
        "geo.divisions: ReadOnly",
        "geo.address_usage: ReadWrite",
        "geo.holiday_calendars: ReadWrite",
        "geo.holiday_categories: ReadOnly",
        "geo.holidays: ReadWrite",
        "geo.languages: ReadOnly",
        "geo.localities: ReadOnly",
        "identity.account_recoveries: Private",
        "identity.accounts: Private",
        "identity.email_changes: Private",
        "identity.legal_acceptances: Private",
        "identity.legal_documents: ReadOnly",
        "identity.password_resets: Private",
        "identity.passwords: Private",
        "identity.registrations: Private",
        "identity.sessions: Private",
        "identity.subjects: Private",
        "widgets.material_prices: ReadWrite",
        "widgets.materials: ReadOnly",
        "widgets.technician_backups: Private",
        "widgets.technicians: Private",
    ];

    public static IEnumerable<Func<ModuleDbContext>> Contexts() =>
        PlatformAssemblies.ModuleInfrastructure.SelectMany(assembly =>
            assembly
                .GetTypes()
                .Where(type => type.IsSubclassOf(typeof(ModuleDbContext)) && !type.IsAbstract)
                .Select(type =>
                    (Func<ModuleDbContext>)(
                        () => ModuleDbContextFactory.Create(type, SchemaOf(assembly), "Host=unused")
                    )
                )
        );

    [Test]
    [MethodDataSource(nameof(Contexts))]
    public async Task EveryModelChange_HasItsMigration(ModuleDbContext context)
    {
        await using var _ = context;

        await Assert.That(context.Database.HasPendingModelChanges()).IsFalse();
    }

    [Test]
    [MethodDataSource(nameof(Contexts))]
    public async Task EveryTable_CarriesTheTenantColumn(ModuleDbContext context)
    {
        await using var _ = context;

        var missing = context
            .Model.GetEntityTypes()
            .Where(entity =>
                entity.GetGlobalAccess() is null
                && !Columns(entity.GetProperties()).Contains(TenantColumn, StringComparer.Ordinal)
            );

        await Assert.That(missing.Select(entity => entity.Name).ToArray()).IsEmpty();
    }

    [Test]
    public async Task EveryGlobalTable_IsInTheReviewedList()
    {
        List<string> global = [];
        foreach (var create in Contexts())
        {
            await using var context = create();
            global.AddRange(
                context
                    .Model.GetEntityTypes()
                    .Where(entity => entity.GetGlobalAccess() is not null)
                    .Select(entity => $"{entity.GetSchema()}.{entity.GetTableName()}: {entity.GetGlobalAccess()}")
            );
        }

        await Assert.That(global.Distinct(StringComparer.Ordinal)).IsEquivalentTo(GlobalTables);
    }

    [Test]
    [MethodDataSource(nameof(Contexts))]
    public async Task EveryUniqueIndex_StartsWithTheTenantColumn(ModuleDbContext context)
    {
        await using var _ = context;

        var unscoped = context
            .Model.GetEntityTypes()
            .Where(entity => entity.GetGlobalAccess() is null)
            .SelectMany(entity => entity.GetIndexes())
            .Where(index => index.IsUnique && index.Properties[0] is not IProperty { Name: TenantProperty });

        await Assert.That(unscoped.Select(index => index.GetDatabaseName()).ToArray()).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(Contexts))]
    public async Task EveryAggregate_MapsVersionAsItsConcurrencyToken(ModuleDbContext context)
    {
        await using var _ = context;

        var aggregates = context
            .Model.GetEntityTypes()
            .Where(entity => typeof(IAggregateRoot).IsAssignableFrom(entity.ClrType))
            .ToList();
        var unversioned = aggregates.Where(entity =>
            entity.FindProperty(nameof(IAggregateRoot.Version)) is not { IsConcurrencyToken: true }
        );

        // A module made only of reviewed files, or of nothing yet, has nothing the application changes and so nothing
        // to version. A module with anything the application writes must have its aggregates found here, or the scan
        // would pass by finding nothing.
        var changes = context
            .Model.GetEntityTypes()
            .Where(entity => !entity.ClrType.Assembly.GetName().Name!.StartsWith(Platform, StringComparison.Ordinal))
            .Any(entity => entity.GetGlobalAccess() != GlobalAccess.ReadOnly);

        await Assert.That(aggregates.Count > 0 || !changes).IsTrue();
        await Assert.That(unversioned.Select(entity => entity.Name).ToArray()).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(Contexts))]
    public async Task EveryTable_LivesInTheModuleSchema(ModuleDbContext context)
    {
        await using var _ = context;

        var foreign = context
            .Model.GetEntityTypes()
            .Where(entity => !string.Equals(entity.GetSchema(), context.Schema, StringComparison.Ordinal));

        await Assert.That(foreign.Select(entity => entity.GetTableName()).ToArray()).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(Contexts))]
    public async Task EveryPersonalValueObject_IsStoredOnlyAsCiphertext(ModuleDbContext context)
    {
        await using var _ = context;

        // A personal value object mapped as an ordinary property would be stored in the clear.
        var inTheClear = context
            .Model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties())
            .Where(property => property.ClrType.IsDefined(typeof(PersonalAttribute), inherit: false));

        await Assert.That(inTheClear.Select(property => property.Name).ToArray()).IsEmpty();
    }

    /// <summary>
    /// A module's schema is its name in lower case: <c>Frappe.Widgets.Infrastructure</c> maps <c>widgets</c>.
    /// </summary>
    private static string SchemaOf(System.Reflection.Assembly infrastructure) =>
        string.Concat(infrastructure.GetName().Name!.Split('.')[1].Select(char.ToLowerInvariant));

    private static IEnumerable<string> Columns(IEnumerable<IProperty> properties) =>
        properties.Select(property => property.GetColumnName());
}
