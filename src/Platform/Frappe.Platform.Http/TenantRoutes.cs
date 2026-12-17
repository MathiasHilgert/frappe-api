namespace Frappe.Platform.Http;

/// <summary>Where the tenant sits in the URL of every tenant-scoped route.</summary>
public static class TenantRoutes
{
    /// <summary>The route parameter that carries the tenant; an endpoint may bind it as a <see cref="Guid"/>.</summary>
    public const string Parameter = "businessId";

    /// <summary>The segment every tenant route starts with, after the version. No global route may use it.</summary>
    public const string Segment = "businesses";

    /// <summary>The prefix of a module's tenant route group for one version of the API.</summary>
    public static string Prefix(int version) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"/v{version}/{Segment}/{{{Parameter}:guid}}");
}
