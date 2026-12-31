using System.Globalization;
using System.Resources;

namespace Frappe.Platform.Http;

/// <summary>
/// The titles of the platform's own problems: <c>ProblemTitles.resx</c> in English and one file per translation. A
/// title is found by the problem's code and, failing that, by its status: the codes that name a status, such as
/// <c>platform.request.not_found</c>, have theirs there. A module has the titles of its codes.
/// </summary>
public static class ProblemTitles
{
    internal static readonly ResourceManager Resources = new(
        "Frappe.Platform.Http.ProblemTitles",
        typeof(ProblemTitles).Assembly
    );

    /// <summary>Returns the title, or <see langword="null"/> for a status the platform never answers with.</summary>
    /// <param name="code">The problem's code.</param>
    /// <param name="status">The problem's HTTP status.</param>
    /// <param name="locale">The BCP-47 tag of the reader's language; English when there is no translation.</param>
    public static string? Of(string? code, int status, string? locale)
    {
        var culture = locale is null ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(locale);
        return (code is null ? null : Resources.GetString(code, culture))
            ?? Resources.GetString(string.Create(CultureInfo.InvariantCulture, $"status.{status}"), culture);
    }
}
