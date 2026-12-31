using System.Text.RegularExpressions;

namespace Frappe.Branches.Domain.Options;

/// <summary>
/// What tells one option of a list of ours from the others, such as <c>food_truck</c>. It never changes.
/// </summary>
internal static partial class OptionCode
{
    public const int MaxLength = 40;

    /// <summary>Whether it could be one. Whether there is an option with it, its list says.</summary>
    public static bool IsOne(string? value) => value is not null && Shape().IsMatch(value);

    [GeneratedRegex(
        @"^[a-z][a-z_]{0,39}\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Shape();
}
