using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.UnitTests.Subjects;

public sealed class EmailTests
{
    [Test]
    public async Task AccentsBeforeTheAt_AreRefused_SinceNoMailGetsThere()
    {
        await Assert.That(Email.Create("niño@example.com").Error.Code).IsEqualTo(Email.InvalidCode);
        await Assert.That(Email.Create("Ana@Peña.example").Value.Value).IsEqualTo("ana@peña.example");
    }

    [Test]
    [Arguments("ana@peña.example")]
    [Arguments("Ana@XN--PEA-8MA.example")]
    [Arguments("ana@pen\u0303a.example")]
    [Arguments("ana@peña\u3002example")]
    public async Task DomainWrittenInAnotherWay_IsTheSameAddress(string written) =>
        await Assert.That(Email.Create(written).Value.Value).IsEqualTo("ana@peña.example");

    [Test]
    public async Task DomainThatEndsInADot_IsNoAddress_WhateverTheDot()
    {
        await Assert.That(Email.Create("ana@peña.example.").IsFailure).IsTrue();
        await Assert.That(Email.Create("ana@peña.example\u3002").IsFailure).IsTrue();
    }
}
