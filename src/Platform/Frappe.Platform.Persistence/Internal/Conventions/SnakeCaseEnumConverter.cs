using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Frappe.Platform.Persistence.Internal.Conventions;

/// <summary>Stores an enum as its name in snake_case, so filters such as <c>status = 'open'</c> read naturally.</summary>
internal sealed class SnakeCaseEnumConverter<TEnum>()
    : ValueConverter<TEnum, string>(
        value => Naming.SnakeCase(value.ToString()),
        name => Enum.Parse<TEnum>(Naming.PascalCase(name))
    )
    where TEnum : struct, Enum;
