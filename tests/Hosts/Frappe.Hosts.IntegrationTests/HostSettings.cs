namespace Frappe.Hosts.IntegrationTests;

/// <summary>What every module needs to be configured with for a host to start.</summary>
internal static class HostSettings
{
    public static void AddTo(IDictionary<string, string?> settings)
    {
        settings["Widgets:Acme:WebhookSecret"] = "acme-signing-secret";
        settings["Widgets:Calibrator:BaseAddress"] = "https://calibrator.test/";
        settings["Widgets:Calibrator:ApiKey"] = "calibrator-key";
        settings["Geo:Holidays:Official:BaseAddress"] = "https://ministry.test/";
        settings["Geo:Addresses:Google:BaseAddress"] = "https://google.test/";
        settings["Geo:Addresses:Google:GeocodingAddress"] = "https://geocoding.test/";
        settings["Geo:Addresses:Georef:BaseAddress"] = "https://georef.test/api/";
        settings["Translations:DeepL:BaseAddress"] = "https://deepl.test/";
        settings["Identity:CodeKey"] = Convert.ToBase64String(new byte[32]);
        settings["Businesses:InvitationKey"] = Convert.ToBase64String(new byte[32]);
        settings["Console:Address"] = "https://console.test/";
        settings["Identity:LeakedPasswords:BaseAddress"] = "https://leaks.test/";
    }
}
