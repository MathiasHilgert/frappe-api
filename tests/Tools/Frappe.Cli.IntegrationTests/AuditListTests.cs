using System.Text.RegularExpressions;
using Frappe.Cli.Contracts;

namespace Frappe.Cli.IntegrationTests;

/// <summary>The audit keeps for years what it keeps: a secret that got in could not be taken out.</summary>
public sealed partial class AuditListTests
{
    [Test]
    public async Task FieldThatSoundsLikeASecret_IsNeverKept()
    {
        var suspicious = AuditDocument.Lines(AllModules.Descriptors).Where(line => KeptSecret().IsMatch(line));

        await Assert.That(suspicious).IsEmpty();
    }

    [Test]
    [Arguments("identity.subject password.hash: kept", true)]
    [Arguments("orders.terminal api_key: kept", true)]
    [Arguments("orders.terminal access_token_value: kept", true)]
    [Arguments("identity.subject password.hash: secret", false)]
    [Arguments("identity.subject password.changed_at: kept", false)]
    [Arguments("widgets.widget name: kept", false)]
    public async Task Suspicion_FallsOnTheField_AndOnlyWhenItIsKept(string line, bool falls) =>
        await Assert.That(KeptSecret().IsMatch(line)).IsEqualTo(falls);

    [GeneratedRegex(
        @"^\S+ \S*(hash|token|secret|credential|signature|salt|cipher|private_key|api_key|access_key|pin_code|otp|password)(_value|_text)?: kept$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex KeptSecret();
}
