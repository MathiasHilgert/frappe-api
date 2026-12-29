using Frappe.Branches.Domain.Rosters;

namespace Frappe.Branches.UnitTests.Rosters;

public sealed class RaisedMaximumTests
{
    [Test]
    [Arguments(null, false)]
    [Arguments(49, false)]
    [Arguments(50, true)]
    [Arguments(500, true)]
    [Arguments(501, false)]
    public async Task Maximum_IsFromTheOneOfEverybody_ToTheHighest(int? value, bool isValid)
    {
        var maximum = RaisedMaximum.Create(value);

        await Assert.That(maximum.IsSuccess).IsEqualTo(isValid);
        if (isValid)
            await Assert.That(maximum.Value.Value).IsEqualTo(value!.Value);
        else
            await Assert.That(maximum.Error.Message).Contains("from 50 to 500");
    }
}
