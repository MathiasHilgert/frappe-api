using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.UnitTests.Branches;

public sealed class SnapshotLimitTests
{
    [Test]
    [Arguments(0, false)]
    [Arguments(1, true)]
    [Arguments(100, true)]
    [Arguments(101, false)]
    public async Task Page_HasFromOneToAHundred(int value, bool isValid)
    {
        var limit = SnapshotLimit.Create(value);

        await Assert.That(limit.IsSuccess).IsEqualTo(isValid);
        if (isValid)
            await Assert.That(limit.Value.Value).IsEqualTo(value);
        else
            await Assert.That(limit.Error.Message).Contains("from 1 to 100");
    }
}
