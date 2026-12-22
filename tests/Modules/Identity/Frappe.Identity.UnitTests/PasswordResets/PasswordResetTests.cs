using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.PasswordResets;

namespace Frappe.Identity.UnitTests.PasswordResets;

public sealed class PasswordResetTests
{
    [Test]
    public async Task Reset_IsUsedOnce_WhateverTheClockOfWhoeverUsesItSays()
    {
        var reset = PasswordReset.Request(PasswordResetId.New(), Fixtures.Martina.Email, Fixtures.Noon);

        var first = reset.Use(Fixtures.Noon.AddMinutes(-1));
        var again = reset.Use(Fixtures.Noon.AddMinutes(1));

        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(again.Error.Code).IsEqualTo(CodeErrors.RejectedCode);
        await Assert.That(reset.ClosedAt).IsEqualTo(Fixtures.Noon.AddMinutes(-1));
    }
}
