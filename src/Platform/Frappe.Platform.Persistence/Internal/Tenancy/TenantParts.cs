using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal.Tenancy;

/// <summary>
/// Everything that keeps something of a tenant. The tables come from the model of each module, so a new one is emptied with
/// the rest and nobody has to remember it.
/// </summary>
internal sealed class TenantParts(IEnumerable<ModuleDbContextRegistration> modules, IEnumerable<TenantPart> others)
{
    // Never opened: only the model is read.
    private const string NoConnection = "Host=model-only";

    private readonly Lazy<IReadOnlyList<TenantTables>> _tables = new(() => [.. modules.Select(Of), OfThePlatform()]);

    public IReadOnlyList<TenantTables> Tables => _tables.Value;

    public IReadOnlyList<string> Names =>
        [.. Tables.Select(tables => tables.Part), .. others.Select(part => part.Name)];

    /// <summary>
    /// The tables of a tenant, the ones that point to another before it. A cycle stops the start of whoever asks: no order
    /// would empty it.
    /// </summary>
    internal static IReadOnlyList<string> InOrder(IModel model)
    {
        var owned = model
            .GetEntityTypes()
            .Where(entity =>
                !MessagingTables.Owns(entity.ClrType) && entity.FindProperty(ShadowProperties.TenantId) is not null
            )
            .ToLookup(entity => entity.GetTableName()!, StringComparer.Ordinal);
        var pointsTo = owned.ToDictionary(
            table => table.Key,
            table =>
                table
                    .SelectMany(entity => entity.GetForeignKeys())
                    .Select(key => key.PrincipalEntityType.GetTableName()!)
                    .Where(other => !string.Equals(other, table.Key, StringComparison.Ordinal))
                    .ToHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal
        );
        List<string> order = [];
        while (pointsTo.Count > 0)
        {
            var free = pointsTo
                .Keys.Where(table => !pointsTo.Values.Any(others => others.Contains(table)))
                .Order(StringComparer.Ordinal)
                .ToList();
            if (free.Count == 0)
            {
                throw new InvalidOperationException(
                    $"The tables {string.Join(", ", pointsTo.Keys)} point to each other, so no order empties them of a tenant."
                );
            }

            order.AddRange(free);
            free.ForEach(table => pointsTo.Remove(table));
        }

        return order;
    }

    private static TenantTables Of(ModuleDbContextRegistration module)
    {
        using var context = ModuleDbContextFactory.Create(module.Context, module.Module, NoConnection);
        return new(
            module.Module,
            [
                .. InOrder(context.Model).Select(table => Delete(Sql.Table(module.Module, table))),
                // What was published goes by itself in days. One that was refused would stay for ever, with what it says.
                Delete(Sql.Table(module.Module, MessagingTables.Outbox)) + " AND error IS NOT NULL",
            ]
        );
    }

    private static TenantTables OfThePlatform() =>
        new(
            PlatformSchema.Name,
            [.. PlatformSchema.TenantTables.Select(table => Delete(Sql.Table(PlatformSchema.Name, table)))]
        );

    private static string Delete(string table) => $"DELETE FROM {table} WHERE tenant_id = $1";
}
