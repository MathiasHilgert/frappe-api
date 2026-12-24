using Frappe.Audit.Domain.Inspections;

namespace Frappe.Audit.UnitTests.Inspections;

public sealed class TrailSizeTests
{
    [Test]
    [Arguments(null, 100)]
    [Arguments("1", 1)]
    [Arguments("1000", TrailSize.Max)]
    public async Task Size_IsTheOneAskedFor_OrTheUsualOne(string? text, int size)
    {
        await Assert.That(TrailSize.Create(text).Value.Value).IsEqualTo(size);
    }

    [Test]
    [Arguments("0")]
    [Arguments("1001")]
    [Arguments("-5")]
    [Arguments("many")]
    [Arguments("")]
    public async Task WhatIsNoSize_IsRefused(string text)
    {
        await Assert.That(TrailSize.Create(text).Error.Code).IsEqualTo(TrailSize.InvalidCode);
    }
}
