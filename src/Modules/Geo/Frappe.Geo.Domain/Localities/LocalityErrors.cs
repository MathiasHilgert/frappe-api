using Frappe.Platform.Primitives;

namespace Frappe.Geo.Domain.Localities;

internal static class LocalityErrors
{
    public const string TooManyCode = "geo.locality.too_many";
    public const string NotFoundCode = "geo.locality.not_found";

    /// <summary>Says nothing of the code: it is the caller's own text.</summary>
    public static Error NotFound(LocalityCode code) =>
        Error.NotFound(NotFoundCode, "No locality of this country has this code.");

    /// <summary>
    /// The locality something was asked for does not exist. It names the parameter that carried the code, so the
    /// caller knows which of the things it sent is the one missing.
    /// </summary>
    public static Error NotFoundAs(string parameter) =>
        Error.NotFound(NotFoundCode, $"No locality of this country has the code given as '{parameter}'.");

    public static Error TooMany(int most) => Error.Validation(TooManyCode, $"Up to {most} places are named at once.");
}
