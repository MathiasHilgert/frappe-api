namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// The jobs with no relay running: a row that waits to be published or processed has to stay waiting while a test
/// proves that nobody deletes it.
/// </summary>
public sealed class RetentionApp : JobsApp
{
    /// <summary>A key that was current once and is still needed to read what it protected.</summary>
    public const string RetiredKey = "k0";

    protected override bool RunsMessaging => false;

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        base.ConfigureSettings(settings);
        settings["PersonalData:Keys:" + RetiredKey] = Convert.ToBase64String(
            System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)
        );
    }
}
