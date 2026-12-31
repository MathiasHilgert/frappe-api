using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts;

/// <summary>
/// How the public reaches a business and where it follows it. The telephones and the mail of a small one are often of a
/// person.
/// </summary>
/// <param name="Phone">With the code of its country, as <c>+5491155550000</c>.</param>
/// <param name="Whatsapp">Written as the telephone.</param>
/// <param name="Email">An address of mail.</param>
/// <param name="Website">The address of its site.</param>
/// <param name="Instagram">Its user, without the <c>@</c>, as in the other networks.</param>
/// <param name="Facebook">Its user or its page.</param>
/// <param name="Tiktok">Its user of TikTok.</param>
/// <param name="X">Its user of X.</param>
[PersonalData]
public sealed record BusinessContact(
    string? Phone,
    string? Whatsapp,
    string? Email,
    string? Website,
    string? Instagram,
    string? Facebook,
    string? Tiktok,
    string? X
)
{
    /// <summary>Nothing of it: the generated one would put a telephone and an address in a log.</summary>
    public override string ToString() => nameof(BusinessContact);
}
