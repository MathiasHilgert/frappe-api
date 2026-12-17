using System.Text;

namespace Frappe.Platform.Persistence.Internal;

internal static class Naming
{
    /// <summary>Turns <c>OpenTable</c> into <c>open_table</c>.</summary>
    public static string SnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 4);
        for (var index = 0; index < name.Length; index++)
        {
            var character = name[index];
            if (char.IsUpper(character) && index > 0 && (!char.IsUpper(name[index - 1]) || NextIsLower(name, index)))
                builder.Append('_');

            builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }

    /// <summary>Turns <c>open_table</c> into <c>OpenTable</c>.</summary>
    public static string PascalCase(string name)
    {
        var builder = new StringBuilder(name.Length);
        var upper = true;
        foreach (var character in name)
        {
            if (character == '_')
            {
                upper = true;
                continue;
            }

            builder.Append(upper ? char.ToUpperInvariant(character) : character);
            upper = false;
        }

        return builder.ToString();
    }

    private static bool NextIsLower(string name, int index) => index + 1 < name.Length && char.IsLower(name[index + 1]);
}
