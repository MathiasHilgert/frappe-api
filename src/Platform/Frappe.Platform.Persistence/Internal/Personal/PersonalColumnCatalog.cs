using Frappe.Platform.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal.Personal;

/// <summary>Every column of personal data in the loaded modules, read from their models.</summary>
internal sealed class PersonalColumnCatalog(IEnumerable<ModuleDbContextRegistration> modules)
{
    // Never opened: only the model is read.
    private const string NoConnection = "Host=model-only";

    private readonly Lazy<IReadOnlyList<PersonalColumn>> _columns = new(() => [.. modules.SelectMany(ColumnsOf)]);

    public IReadOnlyList<PersonalColumn> Columns => _columns.Value;

    private static List<PersonalColumn> ColumnsOf(ModuleDbContextRegistration module)
    {
        using var context = ModuleDbContextFactory.Create(module.Context, module.Module, NoConnection);
        return
        [
            .. context
                .Model.GetEntityTypes()
                .SelectMany(entity =>
                    PersonalProperty.Of(entity.ClrType).Select(property => Column(entity, property.Name))
                ),
        ];
    }

    private static PersonalColumn Column(IEntityType entity, string property) =>
        new(
            $"{entity.GetSchema()}.{entity.GetTableName()}",
            $"{Quote(entity.GetSchema()!)}.{Quote(entity.GetTableName()!)}",
            entity.FindProperty(ShadowProperties.Protected(property))!.GetColumnName(),
            [.. entity.FindPrimaryKey()!.Properties.Select(part => part.GetColumnName())],
            entity.GetGlobalAccess() is not null
        );

    private static string Quote(string identifier) =>
        "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
