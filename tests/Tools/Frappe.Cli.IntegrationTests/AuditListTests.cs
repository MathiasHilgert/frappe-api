using System.Text.RegularExpressions;
using Frappe.Cli.Contracts;

namespace Frappe.Cli.IntegrationTests;

/// <summary>The audit keeps for years what it keeps: a secret that got in could not be taken out.</summary>
public sealed partial class AuditListTests
{
    [Test]
    public async Task FieldThatSoundsLikeASecretOrLikeAPerson_IsNeverKept()
    {
        var suspicious = AuditDocument.Lines(AllModules.Descriptors).Where(line => KeptSecret().IsMatch(line));

        await Assert.That(suspicious).IsEmpty();
    }

    [Test]
    public async Task WhatIsLeftOut_AlwaysSaysWhy()
    {
        var silent = AuditDocument
            .Lines(AllModules.Descriptors)
            .Where(line => line.EndsWith(AuditDocument.Unexplained, StringComparison.Ordinal));

        await Assert.That(silent).IsEmpty();
    }

    /// <summary>Reading the audit is no way around the permissions of a module.</summary>
    [Test]
    public async Task WhatBelongsToATenant_SaysWhichPermissionShowsItsValues()
    {
        var open = AuditDocument
            .Lines(AllModules.Descriptors)
            .Where(line => line.EndsWith(AuditDocument.Unassigned, StringComparison.Ordinal));

        await Assert.That(open).IsEmpty();
    }

    /// <summary>A person reads "Archive a widget", and not the name of a class.</summary>
    [Test]
    public async Task WhateverTheAuditNames_HasATextForPeople() =>
        await Assert.That(AuditDocument.Untold(AllModules.Descriptors)).IsEmpty();

    [Test]
    [Arguments("identity.subject password.hash: kept", true)]
    [Arguments("orders.terminal api_key: kept", true)]
    [Arguments("orders.terminal access_token_value: kept", true)]
    [Arguments("identity.subject password.hash: secret", false)]
    [Arguments("identity.subject password.changed_at: kept", false)]
    [Arguments("widgets.widget name: kept", false)]
    [Arguments("orders.thing pin: kept", true)]
    [Arguments("orders.thing tokens: kept", true)]
    [Arguments("orders.thing api_keys: kept", true)]
    [Arguments("orders.thing recovery_codes: kept", true)]
    [Arguments("orders.thing access_code: kept", true)]
    [Arguments("orders.thing passphrase: kept", true)]
    [Arguments("orders.thing signing_key: kept", true)]
    [Arguments("orders.thing owner.email: kept", true)]
    [Arguments("orders.thing phone: kept", true)]
    [Arguments("orders.thing family_name: kept", true)]
    [Arguments("orders.thing shipping: kept", false)]
    [Arguments("orders.thing email: personal", false)]
    public async Task Suspicion_FallsOnTheField_AndOnlyWhenItIsKept(string line, bool falls) =>
        await Assert.That(KeptSecret().IsMatch(line)).IsEqualTo(falls);

    /// <summary>Names of what lets somebody in, and of what is of a person, wherever they are in the field.</summary>
    [GeneratedRegex(
        @"^\S+ (\S*[._])?(hash|token|secret|credential|signature|salt|cipher|password|passphrase|passcode|pin|otp|cvv|(api|access|signing|private|recovery|backup|security)_(key|code)|e?mail|phone|mobile|birth_?(date|day)|(given|family|first|last|full)_name|tax_id|document_number|iban|address_line)s?(_(value|text))?: kept$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex KeptSecret();
}
