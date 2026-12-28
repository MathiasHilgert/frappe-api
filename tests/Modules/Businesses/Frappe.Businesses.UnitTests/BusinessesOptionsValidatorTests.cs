using Frappe.Businesses.Infrastructure;

namespace Frappe.Businesses.UnitTests;

public sealed class BusinessesOptionsValidatorTests
{
    [Test]
    public async Task Host_StartsWithAKey() =>
        await Assert.That(Validate(Convert.ToBase64String(new byte[32])).Succeeded).IsTrue();

    [Test]
    [Arguments("")]
    [Arguments("c2hvcnQ=")]
    [Arguments("it is not base64")]
    [Arguments("                                        AAAA")]
    public async Task Host_DoesNotStart_WithAnythingElse_AndSaysWhy(string key) =>
        await Assert.That(string.Join(' ', Validate(key).Failures!)).Contains("Businesses:InvitationKey");

    private static Microsoft.Extensions.Options.ValidateOptionsResult Validate(string key) =>
        new BusinessesOptionsValidator().Validate(name: null, new() { InvitationKey = key });
}
