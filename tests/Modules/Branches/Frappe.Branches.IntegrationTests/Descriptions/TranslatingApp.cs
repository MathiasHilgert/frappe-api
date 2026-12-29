namespace Frappe.Branches.IntegrationTests.Descriptions;

/// <summary>A platform of its own where a text is translated as soon as nobody touches it for a second.</summary>
public sealed class TranslatingApp : BranchesApp
{
    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        base.ConfigureSettings(settings);
        settings["Translations:Quiet"] = "00:00:01";
    }
}
