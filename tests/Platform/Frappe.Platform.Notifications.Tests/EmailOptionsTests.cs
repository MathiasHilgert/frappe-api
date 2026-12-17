using Frappe.Platform.Notifications.Internal;

namespace Frappe.Platform.Notifications.Tests;

public sealed class EmailOptionsTests
{
    [Test]
    [Arguments(null, "no-reply@frappe.test", "http://mail/", "token", false)]
    [Arguments(EmailProvider.Mailpit, "no-reply@frappe.test", "http://mail/", null, true)]
    [Arguments(EmailProvider.Mailpit, "no-reply@frappe.test", null, null, false)]
    [Arguments(EmailProvider.Resend, "no-reply@frappe.test", null, "token", true)]
    [Arguments(EmailProvider.Resend, "no-reply@frappe.test", null, " ", false)]
    [Arguments(EmailProvider.Resend, "nobody", null, "token", false)]
    public async Task Options_AreValid_OnlyWithWhatTheProviderNeeds(
        EmailProvider? provider,
        string from,
        string? endpoint,
        string? token,
        bool valid
    )
    {
        var options = new EmailOptions
        {
            Provider = provider,
            From = from,
            Endpoint = endpoint is null ? null : new Uri(endpoint),
            ApiToken = token,
        };

        await Assert.That(new EmailOptionsValidator().Validate(name: null, options).Succeeded).IsEqualTo(valid);
    }
}
