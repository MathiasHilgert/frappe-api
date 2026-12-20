namespace Frappe.Geo.IntegrationTests;

/// <summary>
/// The module with providers it waits long for: long enough for anything that asks again on its own to do so.
/// </summary>
public sealed class PatientApp : GeoApp
{
    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        base.ConfigureSettings(settings);
        settings["Geo:Addresses:Google:Timeout"] = "00:00:12";
        settings["Geo:Addresses:Georef:Timeout"] = "00:00:12";
    }
}
