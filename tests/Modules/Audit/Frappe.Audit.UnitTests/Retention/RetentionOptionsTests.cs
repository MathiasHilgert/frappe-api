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
}
