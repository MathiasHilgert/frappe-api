using System.Globalization;
using System.Resources;
using Frappe.Platform.Http;
using Frappe.Platform.Modules;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>
/// What a person is told an error is. Each module says it for its own codes, in its <c>ErrorTexts.resx</c>, and the
/// platform for the rest.
/// </summary>
internal sealed class ErrorTitles(IEnumerable<ModuleDescriptor> modules)
{
    private readonly Lazy<ILookup<string, ResourceManager>> _files = new(() =>
        modules
            .SelectMany(module => module.TextFiles("ErrorTexts").Select(file => (module.Name, File: file)))
            .ToLookup(found => found.Name, found => found.File, StringComparer.Ordinal)
    );

    /// <summary>The title of a code; the one of its status when nobody wrote one.</summary>
    /// <param name="code">The problem's code, which starts with the name of its module.</param>
    /// <param name="status">The problem's HTTP status.</param>
    /// <param name="locale">The BCP-47 tag of the reader's language; English when there is no translation.</param>
    public string? Of(string? code, int status, string? locale) =>
        OfModule(code, locale) ?? ProblemTitles.Of(code, status, locale);

    private string? OfModule(string? code, string? locale)
    {
        if (code is null)
            return null;

        var culture = locale is null ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(locale);
        return _files
            .Value[code.Split('.', 2)[0]]
            .Select(file => file.GetString(code, culture))
            .FirstOrDefault(title => title is not null);
    }
}
