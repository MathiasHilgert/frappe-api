using Frappe.Audit.Domain.Seals;

namespace Frappe.Audit.UnitTests.Seals;

public sealed class SealNumberTests
{
    [Test]
    public async Task Number_IsReadFromItsText_AndMayBeLeftOut()
    {
        await Assert.That(SealNumber.Optional(null).Value).IsNull();
        await Assert.That(SealNumber.Optional("1").Value).IsEqualTo(new SealNumber(1));
        await Assert.That(SealNumber.Optional("42").Value).IsEqualTo(new SealNumber(42));
    }

    [Test]
    [Arguments("0")]
    [Arguments("-1")]
    [Arguments("last")]
    [Arguments("")]
    public async Task WhatIsNoNumber_IsRefused(string text)
    {
        await Assert.That(SealNumber.Optional(text).Error.Code).IsEqualTo(SealNumber.InvalidCode);
    }
}
