namespace Frappe.Businesses.IntegrationTests.Profiles;

/// <summary>A platform of its own where a text is translated as soon as nobody touches it for a second.</summary>
public sealed class TranslatingApp : BusinessesApp
{
    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        base.ConfigureSettings(settings);
        settings["Translations:Quiet"] = "00:00:01";
    }
}
