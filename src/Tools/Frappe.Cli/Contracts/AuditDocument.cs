using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence;
using Frappe.Platform.Persistence.Internal;
using Frappe.Platform.Persistence.Internal.Audit;
using Frappe.Platform.Persistence.Migrations;

namespace Frappe.Cli.Contracts;

/// <summary>What the audit writes of each field of each aggregate: a value nobody should see is seen in this list first.</summary>
internal static class AuditDocument
{
    public static IEnumerable<string> Lines(IEnumerable<ModuleDescriptor> modules) =>
        modules.SelectMany(Lines).Order(StringComparer.Ordinal);

    /// <summary>What each command is called in the audit. The history of years is searched by it.</summary>
    public static IEnumerable<string> Actions(IEnumerable<ModuleDescriptor> modules) =>
        modules
            .SelectMany(module =>
                module
                    .Assemblies.SelectMany(assembly => assembly.GetTypes())
                    .Where(type => type is { IsAbstract: false, IsInterface: false } && IsCommand(type))
                    .Select(type => AuditActions.NameOf(module.Name, type))
            )
            .Order(StringComparer.Ordinal);

    private static bool IsCommand(Type type) =>
        Array.Exists(type.GetInterfaces(), contract =>
            contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(ICommand<>)
        );

    private static List<string> Lines(ModuleDescriptor module)
    {
        List<string> lines = [];
        var contexts = module
            .Assemblies.SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsSubclassOf(typeof(ModuleDbContext)) && !type.IsAbstract);
        foreach (var type in contexts)
        {
            // Never opened: only the model is read.
            using var context = ModuleDbContextFactory.Create(type, module.Name, "Host=model-only");
            foreach (var entity in context.Model.GetEntityTypes().Where(AuditFields.IsAudited))
            {
                var name = $"{module.Name}.{Naming.SnakeCase(entity.ClrType.Name)}";
                if (AuditFields.WhyExcluded(entity) is { } reason)
                    lines.Add($"{name}: not audited. {reason}");
                else
                    lines.AddRange(AuditFields.Of(entity).Select(field => Line(name, field)));
            }
        }

        return lines;
    }

    private static string Line(string aggregate, AuditField field)
    {
        var line = $"{aggregate} {field.Name}: {Naming.SnakeCase(field.Treatment.ToString())}";
        return field.Reason is null ? line : $"{line}. {field.Reason}";
    }
}
