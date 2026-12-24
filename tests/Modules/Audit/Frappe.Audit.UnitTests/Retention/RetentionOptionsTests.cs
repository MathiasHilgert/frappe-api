using Frappe.Audit.Infrastructure.Retention;

namespace Frappe.Audit.UnitTests.Retention;

public sealed class RetentionOptionsTests
{
    /// <summary>The database ends nothing younger than thirty days: a setting that asks for it would never be done.</summary>
    [Test]
    [Arguments(29, true)]
    [Arguments(30, false)]
    public async Task LessThanThirtyDays_IsRefused(int days, bool isRefused)
    {
        RetentionOptions options = new() { Address = TimeSpan.FromDays(days) };

        await Assert.That(new RetentionOptionsValidator().Validate(name: null, options).Failed).IsEqualTo(isRefused);
    }

    /// <summary>
    /// Only its entry says whose an address or a device is: once that is gone, nobody could take it out of the audit.
    /// </summary>
    [Test]
    [Arguments(730, 365, 90, 365, false)]
    [Arguments(730, 30, 30, 365, true)]
    [Arguments(37, 37, 30, 37, false)]
    [Arguments(36, 36, 30, 36, true)]
    [Arguments(200, 365, 90, 365, true)]
    // A week of addresses may end six days after the month of its entries.
    [Arguments(730, 365, 358, 365, false)]
    [Arguments(730, 365, 359, 365, true)]
    public async Task WhereItWasDoneFrom_IsNotKeptLongerThanItsEntry(
        int activity,
        int access,
        int address,
        int device,
        bool isRefused
    )
    {
        RetentionOptions options = new()
        {
            Activity = TimeSpan.FromDays(activity),
            Access = TimeSpan.FromDays(access),
            Address = TimeSpan.FromDays(address),
            Device = TimeSpan.FromDays(device),
        };

        await Assert.That(new RetentionOptionsValidator().Validate(name: null, options).Failed).IsEqualTo(isRefused);
    }
}
