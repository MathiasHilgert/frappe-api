using Frappe.Businesses.Domain.Profiles;

namespace Frappe.Businesses.Application.Businesses;

/// <summary>The logo of a business: the one that was chosen last, and where the one that is seen is.</summary>
/// <param name="PictureId">The one that was chosen last.</param>
/// <param name="State">Whether it is seen. While it is not, the one before is.</param>
/// <param name="Refusal">Why it will not be seen, when it was refused. After <c>failed</c> the same one may be chosen again.</param>
/// <param name="LargeUrl">
/// Where the one that is seen is, in WebP and 512 points at most; none when there is none yet, and while the business is not
/// open.
/// </param>
/// <param name="SmallUrl">The same one, of 128 points at most.</param>
internal sealed record BusinessLogo(
    Guid PictureId,
    LogoState State,
    LogoRefusal? Refusal,
    Uri? LargeUrl,
    Uri? SmallUrl
);
