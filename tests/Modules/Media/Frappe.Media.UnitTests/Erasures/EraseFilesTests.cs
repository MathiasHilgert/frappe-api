using Frappe.Media.Application.Erasures.EraseFiles;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Media.UnitTests.Erasures;

public sealed class EraseFilesTests
{
    [Test]
    public async Task BusinessWhoseFilesCannotBeDeleted_StopsNoOther_AndIsStillDue()
    {
        var (first, broken, last) = (NewTenant(), NewTenant(), NewTenant());
        DueErasures erasures = new(first, broken, last);
        EraseFilesHandler handler = new(erasures, new StoreThatFails(broken));

        var result = await handler.Handle(new EraseFiles(), CancellationToken.None);

        await Assert.That(result.IsFailure).IsTrue();
        await Assert.That(erasures.Answered).IsEquivalentTo([first, last]);
    }

    private static TenantId NewTenant() => new(Guid.CreateVersion7());
}
