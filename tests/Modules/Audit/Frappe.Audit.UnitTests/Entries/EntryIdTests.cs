using Frappe.Audit.Domain.Entries;

namespace Frappe.Audit.UnitTests.Entries;

public sealed class EntryIdTests
{
    [Test]
    public async Task Id_IsReadFromItsText()
    {
        var value = Guid.CreateVersion7();

        await Assert.That(EntryId.TryParse(value.ToString(), provider: null, out var id)).IsTrue();
        await Assert.That(id).IsEqualTo(new EntryId(value));
        await Assert.That(EntryId.Parse(value.ToString(), provider: null)).IsEqualTo(id);
    }

    [Test]
    public async Task WhatIsNoId_IsNotRead()
    {
        await Assert.That(EntryId.TryParse("seven", provider: null, out _)).IsFalse();
    }
}
