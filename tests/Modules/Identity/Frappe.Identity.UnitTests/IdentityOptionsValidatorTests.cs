using Frappe.Identity.Infrastructure;

namespace Frappe.Identity.UnitTests;

public sealed class IdentityOptionsValidatorTests
{
    private const string Key = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";
    private const string Address = "help@example.com";

    [Test]
    public async Task Host_StartsWithAKey_AndASupportSomebodyCanWriteTo() =>
        await Assert.That(Validate(Key, Address).Succeeded).IsTrue();

    [Test]
    [Arguments("", Address, "CodeKey")]
    [Arguments("c2hvcnQ=", Address, "CodeKey")]
    [Arguments("                                        AAAA", Address, "CodeKey")]
    [Arguments(Key, "", "Support")]
    [Arguments(Key, "help", "Support")]
    public async Task Host_DoesNotStart_WithAnythingElse_AndSaysWhich(string key, string support, string named) =>
        await Assert.That(string.Join(' ', Validate(key, support).Failures!)).Contains($"Identity:{named}");

    private static Microsoft.Extensions.Options.ValidateOptionsResult Validate(string key, string support) =>
        new IdentityOptionsValidator().Validate(name: null, new() { CodeKey = key, Support = support });
}
