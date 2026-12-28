using Frappe.Identity.Infrastructure;

namespace Frappe.Identity.UnitTests;

public sealed class IdentityOptionsValidatorTests
{
    [Test]
    public async Task Host_StartsWithAKey() =>
        await Assert.That(Validate("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=").Succeeded).IsTrue();

    [Test]
    [Arguments("")]
    [Arguments("c2hvcnQ=")]
    [Arguments("                                        AAAA")]
    public async Task Host_DoesNotStart_WithAnythingElse_AndSaysWhich(string key) =>
        await Assert.That(string.Join(' ', Validate(key).Failures!)).Contains("Identity:CodeKey");

    private static Microsoft.Extensions.Options.ValidateOptionsResult Validate(string key) =>
        new IdentityOptionsValidator().Validate(name: null, new() { CodeKey = key });
}
