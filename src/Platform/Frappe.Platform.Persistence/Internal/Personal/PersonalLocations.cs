using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal.Personal;

internal static class PersonalLocations
{
    /// <summary>The storage location of a personal property of one row; <paramref name="read"/> gives the row's key values.</summary>
    public static PersonalLocation Of(
        IReadOnlyEntityType entity,
        string property,
        Func<IReadOnlyProperty, object?> read
    )
    {
        var column = entity.FindProperty(ShadowProperties.Protected(property))!.GetColumnName();
        var key = entity.FindPrimaryKey()!.Properties.Select(part => Format(part, read(part)));
        return new PersonalLocation($"{entity.GetSchema()}.{entity.GetTableName()}", column, string.Join(',', key));
    }

    private static string Format(IReadOnlyProperty property, object? value)
    {
        var stored = property.GetValueConverter() is { } converter ? converter.ConvertToProvider(value) : value;
        return Convert.ToString(stored, CultureInfo.InvariantCulture) ?? string.Empty;
    }
}
