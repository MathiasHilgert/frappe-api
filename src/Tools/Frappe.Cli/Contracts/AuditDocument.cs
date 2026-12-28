using System.Reflection;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Domain;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Frappe.Platform.Persistence.Internal;
using Frappe.Platform.Persistence.Internal.Audit;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Persistence.Migrations;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Cli.Contracts;

/// <summary>What the audit writes of each field of each aggregate: a value nobody should see is seen in this list first.</summary>
internal static class AuditDocument
{
    /// <summary>What is written of a table that is no aggregate and no part of one, until somebody says why it is left out.</summary>
    public const string Unexplained = "not audited, and nobody says why";

    /// <summary>What an aggregate of a tenant says of who sees its values, until it names a permission.</summary>
    public const string Unassigned = "shown to nobody, and it belongs to a tenant";

    private static readonly Locale English = Locale.Create("en").Value;

    public static IEnumerable<string> Lines(IEnumerable<ModuleDescriptor> modules) =>
        modules.SelectMany(Lines).Order(StringComparer.Ordinal);

    /// <summary>
    /// What each command and each query is called in the audit, and what it is taken for. The history of years is searched
    /// by it.
    /// </summary>
    public static IEnumerable<string> Actions(IEnumerable<ModuleDescriptor> modules) =>
        modules
            .SelectMany(module =>
                module
                    .Assemblies.SelectMany(assembly => assembly.GetTypes())
                    .Where(type => type is { IsAbstract: false, IsInterface: false })
                    .Where(type => Implements(type, typeof(ICommand<>)) || Implements(type, typeof(IQuery<>)))
                    .Select(type => $"{AuditActions.NameOf(module.Name, type)}: {KindOf(type)}")
            )
            .Order(StringComparer.Ordinal);

    /// <summary>
    /// What the audit calls something by a code and no module gives a text for: an action, an aggregate, or a field of one
    /// that a business reads.
    /// </summary>
    public static IEnumerable<string> Untold(IEnumerable<ModuleDescriptor> modules)
    {
        ModuleDescriptor[] loaded = [.. modules];
        AuditCatalog catalog = new(loaded);
        var actions = Actions(loaded).Select(line => line[..line.IndexOf(':', StringComparison.Ordinal)]);
        var aggregates = loaded
            .SelectMany(Entities)
            .Where(one => AuditFields.IsAudited(one.Entity))
            .Select(one => AuditActions.TypeNameOf(one.Module, one.Entity.ClrType.Name));
        return
        [
            .. actions.Where(action =>
                string.Equals(catalog.TextOfAction(action, English), action, StringComparison.Ordinal)
            ),
            .. aggregates.Where(type =>
                string.Equals(catalog.TextOfTarget(type, English), type, StringComparison.Ordinal)
            ),
            .. FieldsRead(loaded)
                .Where(one =>
                    string.Equals(
                        catalog.TextOfField(one.Type, one.Field, English),
                        one.Field,
                        StringComparison.Ordinal
                    )
                )
                .Select(one => $"{one.Type} {one.Field}"),
        ];
    }

    /// <summary>What a business reads the changes of, whether it is shown the values or only that they changed.</summary>
    private static IEnumerable<(string Type, string Field)> FieldsRead(IEnumerable<ModuleDescriptor> modules) =>
        from one in modules.SelectMany(Entities)
        where AuditFields.IsAudited(one.Entity) && AuditFields.WhyExcluded(one.Entity) is null
        where one.Entity.ClrType.IsDefined(typeof(AuditReadByAttribute), inherit: false)
        from field in AuditFields.Of(one.Entity)
        where field.Treatment is not AuditTreatment.Excluded
        select (AuditActions.TypeNameOf(one.Module, one.Entity.ClrType.Name), field.Name);

    /// <summary>What the application writes on its own: neither a part of something else, nor a table of the platform.</summary>
    private static bool IsWritten(IEntityType entity) =>
        entity.GetGlobalAccess() is not GlobalAccess.ReadOnly
        && !MessagingTables.Owns(entity.ClrType)
        && !entity
            .GetForeignKeys()
            .Any(key => key.PrincipalToDependent is { } navigation && AuditFields.IsPart(navigation));

    private static string KindOf(Type message)
    {
        var audited = message.GetCustomAttribute<AuditedAttribute>(inherit: false);
        if (audited?.Kind == AuditKind.Session)
            return "session";

        if (Implements(message, typeof(ICommand<>)))
            return "change";

        return audited is null ? "only when it is refused" : "delicate read";
    }

    private static bool Implements(Type type, Type definition) =>
        Array.Exists(type.GetInterfaces(), contract =>
            contract.IsGenericType && contract.GetGenericTypeDefinition() == definition
        );

    /// <summary>What a module writes on its own, table by table.</summary>
    private static List<(string Module, IEntityType Entity)> Entities(ModuleDescriptor module)
    {
        List<(string Module, IEntityType Entity)> entities = [];
        var contexts = module
            .Assemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsSubclassOf(typeof(ModuleDbContext)) && !type.IsAbstract);
        foreach (var type in contexts)
        {
            // Never opened: only the model is read.
            using var context = ModuleDbContextFactory.Create(type, module.Name, "Host=model-only");
            entities.AddRange(context.Model.GetEntityTypes().Where(IsWritten).Select(entity => (module.Name, entity)));
        }

        return entities;
    }

    private static IEnumerable<string> Lines(ModuleDescriptor module)
    {
        foreach (var (_, entity) in Entities(module))
        {
            var name = AuditActions.TypeNameOf(module.Name, entity.ClrType.Name);
            if (AuditFields.WhyExcluded(entity) is { } reason)
            {
                yield return $"{name}: not audited. {reason}";
            }
            else if (!AuditFields.IsAudited(entity))
            {
                yield return $"{name}: {Unexplained}";
            }
            else
            {
                yield return $"{name}: {ReaderOf(entity)}";
                foreach (var field in AuditFields.Of(entity))
                    yield return Line(name, field);
            }
        }
    }

    /// <summary>Who sees the values of an aggregate in the audit of a tenant.</summary>
    private static string ReaderOf(IEntityType entity)
    {
        if (entity.ClrType.GetCustomAttribute<AuditReadByAttribute>(inherit: false) is { } readBy)
            return $"shown to {readBy.Permission}";

        return entity.GetGlobalAccess() is null ? Unassigned : "shown to nobody in a tenant: it belongs to none";
    }

    private static string Line(string aggregate, AuditField field)
    {
        var line = $"{aggregate} {field.Name}: {Naming.SnakeCase(field.Treatment.ToString())}";
        return field.Reason is null ? line : $"{line}. {field.Reason}";
    }
}
