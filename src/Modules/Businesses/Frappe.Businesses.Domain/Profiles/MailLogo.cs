using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>
/// The logo of a business as its mails carry it: small, and inside them. So a mail that says that it closed still has it,
/// and nothing has to be asked to anybody to write one.
/// </summary>
[NotAudited("It is the logo of the profile again, and the profile is audited.")]
internal sealed class MailLogo(BusinessId businessId, byte[] png)
{
    public BusinessId BusinessId { get; private set; } = businessId;

    public byte[] Png { get; private set; } = png;

    public void Become(byte[] png) => Png = png;
}
