using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Countries;

internal static class CountryErrors
{
    public const string NotFoundCode = "geo.country.not_found";

    /// <summary>Says nothing of the code: it is the caller's own text.</summary>
    public static Error NotFound(CountryCode code) => Error.NotFound(NotFoundCode, "No country has this code.");
}
