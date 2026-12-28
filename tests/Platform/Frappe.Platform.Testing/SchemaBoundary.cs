using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Frappe.Platform.Testing;

/// <summary>
/// No module queries what is stored by another: it keeps the id and asks through the contract. PostgreSQL would let it,
/// because the hosts have one role for every schema, so each command of each test is read here.
/// </summary>
public static partial class SchemaBoundary
{
    private static readonly ConcurrentDictionary<string, bool> Modules = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The schemas of other modules that a text of SQL names.</summary>
    /// <param name="schema">The schema of the module whose SQL it is.</param>
    /// <param name="sql">The SQL.</param>
    /// <param name="modules">The schemas of all the modules.</param>
    public static IReadOnlyList<string> Crossed(string schema, string sql, IEnumerable<string> modules)
    {
        // What is between quotes or commented is a value or a note: 'identity.subject.registered' names no table.
        var named = Qualified()
            .Matches(Unread().Replace(sql, " "))
            .Select(match => match.Groups["schema"].Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return
        [
            .. modules.Where(module =>
                named.Contains(module) && !string.Equals(module, schema, StringComparison.OrdinalIgnoreCase)
            ),
        ];
    }

    internal static void Learn(IEnumerable<string> modules)
    {
        foreach (var module in modules)
            Modules.TryAdd(module, value: true);
    }

    internal static void Check(string schema, string sql)
    {
        if (Crossed(schema, sql, Modules.Keys) is [var other, ..])
        {
            throw new InvalidOperationException(
                $"The module '{schema}' queries the schema of '{other}': it keeps the id, and asks for the rest through the contract.\n{sql}"
            );
        }
    }

    [GeneratedRegex(
        "'(?:[^']|'')*'|--[^\\n]*|/\\*.*?\\*/",
        RegexOptions.Singleline | RegexOptions.CultureInvariant,
        1000
    )]
    private static partial Regex Unread();

    [GeneratedRegex(
        """(?<![\w."])"?(?<schema>[a-z_][a-z0-9_]*)"?\s*\.\s*"?[a-z_]""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        1000
    )]
    private static partial Regex Qualified();
}
