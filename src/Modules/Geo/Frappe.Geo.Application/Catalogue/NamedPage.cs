using Frappe.Platform.Application.Abstractions.Paging;

namespace Frappe.Geo.Application.Catalogue;

/// <summary>
/// A page of a catalogue that is small by nature, such as currencies. A name is stored in every language, so the
/// order by name is made here, in the language of the request, and the code breaks ties.
/// </summary>
internal static class NamedPage
{
    public static OffsetPage<T> Of<T>(
        IEnumerable<T> all,
        Func<T, string> name,
        Func<T, string> code,
        OffsetRequest page
    )
    {
        T[] ordered =
        [
            .. all.OrderBy(name, StringComparer.InvariantCultureIgnoreCase).ThenBy(code, StringComparer.Ordinal),
        ];
        return OffsetPage.From([.. ordered.Skip(page.Skip).Take(page.PageSize)], page, ordered.Length);
    }
}
