using Frappe.Identity.Infrastructure;

namespace Frappe.Identity.UnitTests;

public sealed class IdentityOptionsValidatorTests
{
    private const string Key = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";
    private const string Console = "https://console.example.com/";

    [Test]
    [Arguments(Key, Console)]
    [Arguments(Key, "https://example.com/console/")]
    [Arguments(Key, "http://localhost:5173/")]
    public async Task Host_StartsWithAKeyAndAWholeAddress(string key, string console) =>
        await Assert.That(Validate(key, console).Succeeded).IsTrue();

    [Test]
    [Arguments("", Console, "CodeKey")]
    [Arguments("c2hvcnQ=", Console, "CodeKey")]
    [Arguments("                                        AAAA", Console, "CodeKey")]
    [Arguments(Key, null, "Console")]
    [Arguments(Key, "/console/", "Console")]
    [Arguments(Key, "console.example.com/", "Console")]
    [Arguments(Key, "https://example.com/console", "Console")]
    [Arguments(Key, "http://console.example.com/", "Console")]
    [Arguments(Key, "https://example.com/?next=/", "Console")]
    [Arguments(Key, "javascript:alert(1)/", "Console")]
    public async Task Host_DoesNotStart_WithAnythingElse_AndSaysWhich(string key, string? console, string named) =>
        await Assert.That(string.Join(' ', Validate(key, console).Failures!)).Contains($"Identity:{named}");

    private static Microsoft.Extensions.Options.ValidateOptionsResult Validate(string key, string? console) =>
        new IdentityOptionsValidator().Validate(
            name: null,
            new() { CodeKey = key, Console = console is null ? null : new Uri(console, UriKind.RelativeOrAbsolute) }
        );
}
