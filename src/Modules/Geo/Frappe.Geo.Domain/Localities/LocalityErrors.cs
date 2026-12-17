using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Localities;

internal static class LocalityErrors
{
    public const string NotFoundCode = "geo.locality.not_found";

    /// <summary>Says nothing of the code: it is the caller's own text.</summary>
    public static Error NotFound(LocalityCode code) =>
        Error.NotFound(NotFoundCode, "No locality of this country has this code.");
}
