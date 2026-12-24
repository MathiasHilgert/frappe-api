using Frappe.Audit.Domain;

namespace Frappe.Audit.UnitTests;

public sealed class AuditKeyTests
{
    [Test]
    [Arguments("a")]
    [Arguments("widgets.archive_widget")]
    [Arguments("ñandú 🦤")]
    public async Task Text_IsAKey(string text)
    {
        await Assert.That(AuditKey.Create(text).Value.Value).IsEqualTo(text);
    }

    /// <summary>The database can hold none of these, or is found by none: they would answer with a failure of the server.</summary>
    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("a\0b")]
    [Arguments("a\nb")]
    [Arguments("a\ud83d")]
    public async Task WhatCannotBeFound_IsNoKey(string? text)
    {
        await Assert.That(AuditKey.Create(text).Error.Code).IsEqualTo(AuditKey.InvalidCode);
    }

    [Test]
    [Arguments(AuditKey.MaxLength, true)]
    [Arguments(AuditKey.MaxLength + 1, false)]
    public async Task LongestKey_HasTheMostCharacters(int length, bool isKey)
    {
        await Assert.That(AuditKey.Create(new string('a', length)).IsSuccess).IsEqualTo(isKey);
    }

    [Test]
    public async Task KeyThatMayBeLeftOut_IsNoneOrAKey_AndNeverAWrongOne()
    {
        await Assert.That(AuditKey.Optional(null).Value).IsNull();
        await Assert.That(AuditKey.Optional("user").Value).IsEqualTo(AuditKey.FromStorage("user"));
        await Assert.That(AuditKey.Optional(string.Empty).Error.Code).IsEqualTo(AuditKey.InvalidCode);
    }

    [Test]
    public async Task Id_NeedsItsKind()
    {
        await Assert.That(AuditKey.KindOf(kind: null, "7").Error.Code).IsEqualTo(AuditKey.KindMissingCode);
        await Assert.That(AuditKey.KindOf("user", "7").Value).IsEqualTo(AuditKey.FromStorage("user"));
        await Assert.That(AuditKey.KindOf("user", id: null).Value).IsEqualTo(AuditKey.FromStorage("user"));
        await Assert.That(AuditKey.KindOf(kind: null, id: null).Value).IsNull();
    }
}
