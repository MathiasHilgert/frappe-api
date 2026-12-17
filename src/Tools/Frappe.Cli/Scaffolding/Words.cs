using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Frappe.Cli.Scaffolding;

/// <summary>Turns the one name a developer types into the forms the naming rules ask for.</summary>
[SuppressMessage(
    "Globalization",
    "CA1308:Normalize strings to uppercase",
    Justification = "Schemas, routes and contract names are lower-case by grammar; nothing is compared after normalizing."
)]
internal static partial class Words
{
    private static readonly Dictionary<string, string> Irregular = new(StringComparer.Ordinal)
    {
        ["Begin"] = "Begun",
        ["Build"] = "Built",
        ["Buy"] = "Bought",
        ["Choose"] = "Chosen",
        ["Cut"] = "Cut",
        ["Find"] = "Found",
        ["Give"] = "Given",
        ["Hold"] = "Held",
        ["Keep"] = "Kept",
        ["Leave"] = "Left",
        ["Lose"] = "Lost",
        ["Make"] = "Made",
        ["Pay"] = "Paid",
        ["Put"] = "Put",
        ["Read"] = "Read",
        ["Sell"] = "Sold",
        ["Send"] = "Sent",
        ["Set"] = "Set",
        ["Split"] = "Split",
        ["Take"] = "Taken",
        ["Withdraw"] = "Withdrawn",
        ["Write"] = "Written",
    };

    // Verbs whose last consonant doubles. English has no rule that tells Cancel from Open.
    private static readonly HashSet<string> Doubling = new(StringComparer.Ordinal)
    {
        "Admit",
        "Cancel",
        "Commit",
        "Drop",
        "Log",
        "Permit",
        "Plan",
        "Refer",
        "Scan",
        "Ship",
        "Skip",
        "Stop",
        "Submit",
        "Swap",
        "Tag",
        "Transfer",
        "Unplug",
    };

    public static bool IsPascal(string name) => Pascal().IsMatch(name);

    /// <summary><c>PlaceOrder</c> is <c>Place</c> and <c>Order</c>.</summary>
    public static IReadOnlyList<string> Split(string pascal) =>
        [.. Word().Matches(pascal).Select(match => match.Value)];

    public static string Lower(string name) => name.ToLowerInvariant();

    public static string Snake(string pascal) => string.Join('_', Split(pascal)).ToLowerInvariant();

    public static string Kebab(string pascal) => string.Join('-', Split(pascal)).ToLowerInvariant();

    /// <summary>The words of a name as they read in a sentence.</summary>
    public static string Sentence(string pascal) => string.Join(' ', Split(pascal)).ToLowerInvariant();

    public static string Camel(string pascal) => char.ToLowerInvariant(pascal[0]) + pascal[1..];

    public static string Plural(string noun) =>
        noun switch
        {
            [.., var before, 'y'] when !IsVowel(before) => noun[..^1] + "ies",
            [.., 's'] or [.., 'x'] or [.., 'z'] or [.., 'c' or 's', 'h'] => noun + "es",
            _ => noun + "s",
        };

    /// <summary>The past participle, which names what happened: <c>Place</c> gives <c>Placed</c>.</summary>
    public static string Participle(string verb)
    {
        if (Irregular.TryGetValue(verb, out var irregular))
            return irregular;
        if (Doubling.Contains(verb))
            return verb + verb[^1] + "ed";

        return verb switch
        {
            [.., 'e'] => verb + "d",
            [.., var before, 'y'] when !IsVowel(before) => verb[..^1] + "ied",
            _ => verb + "ed",
        };
    }

    private static bool IsVowel(char letter) => "aeiouAEIOU".Contains(letter, StringComparison.Ordinal);

    [GeneratedRegex(@"\A([A-Z][a-z0-9]*)+\z", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex Pascal();

    [GeneratedRegex("[A-Z][a-z0-9]*", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Word();
}
