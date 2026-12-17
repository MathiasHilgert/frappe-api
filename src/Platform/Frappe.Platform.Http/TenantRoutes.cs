namespace Frappe.Platform.Http;

/// <summary>Where the tenant sits in the URL of every tenant-scoped route.</summary>
public static class TenantRoutes
{
    /// <summary>The route parameter that carries the tenant; an endpoint may bind it as a <see cref="Guid"/>.</summary>
    public const string Parameter = "businessId";

    /// <summary>The prefix of a module's route group for one version of the API.</summary>
    public static string Prefix(int version) =>
        string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"/v{version}/businesses/{{{Parameter}:guid}}"
        );
}
