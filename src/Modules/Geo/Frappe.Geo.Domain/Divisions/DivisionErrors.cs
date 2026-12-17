using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Divisions;

internal static class DivisionErrors
{
    public const string NotFoundCode = "geo.division.not_found";
    public const string KindNotFoundCode = "geo.division_kind.not_found";

    /// <summary>Says nothing of the code: it is the caller's own text.</summary>
    public static Error NotFound(DivisionCode code) =>
        Error.NotFound(NotFoundCode, "No division of this country has this code.");

    /// <summary>
    /// The division a list was narrowed by does not exist. It names the parameter that carried the code, so the
    /// caller knows which of the things it sent is the one missing; the code itself is the caller's own text.
    /// </summary>
    public static Error NotFoundAs(string parameter) =>
        Error.NotFound(NotFoundCode, $"No division of this country has the code given as '{parameter}'.");

    /// <summary>The level a list was narrowed by is not one its country names.</summary>
    public static Error KindNotFound(string parameter) =>
        Error.NotFound(
            KindNotFoundCode,
            $"This country names no level of divisions with the code given as '{parameter}'."
        );
}
