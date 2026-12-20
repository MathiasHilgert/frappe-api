using System.Globalization;

namespace Frappe.Platform.Http;

/// <summary>Where the routes that belong to no tenant live.</summary>
public static class GlobalRoutes
{
    /// <summary>The prefix of the global routes of every module for one version of the API.</summary>
    public static string Prefix(int version) => string.Create(CultureInfo.InvariantCulture, $"/v{version}");
}
