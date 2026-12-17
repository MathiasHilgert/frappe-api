namespace Frappe.Platform.Http;

/// <summary>Where provider webhooks arrive.</summary>
public static class WebhookRoutes
{
    public const string Prefix = "/webhooks";

    public static string Path(string provider) => $"{Prefix}/{provider}";
}
