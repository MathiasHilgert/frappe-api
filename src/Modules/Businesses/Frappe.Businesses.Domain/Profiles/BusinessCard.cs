using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>
/// The little of a <see cref="Profile"/> that is read from outside of the business: in the list of somebody's businesses,
/// or when nobody said what language to speak. It is written with the profile, in the same save.
/// </summary>
[NotAudited("It repeats what the profile says, and the profile is audited.")]
internal sealed class BusinessCard
{
    private BusinessCard(
        BusinessId businessId,
        BusinessName name,
        BusinessTypeCode mainType,
        Locale language,
        Uri? logoUrl
    )
    {
        BusinessId = businessId;
        Name = name;
        MainType = mainType;
        Language = language;
        LogoUrl = logoUrl;
    }

    public BusinessId BusinessId { get; private set; }

    public BusinessName Name { get; private set; }

    public BusinessTypeCode MainType { get; private set; }

    public Locale Language { get; private set; }

    /// <summary>Where the small logo is; none when it has no logo.</summary>
    public Uri? LogoUrl { get; private set; }

    public static BusinessCard Of(Profile profile) =>
        new(profile.Id, profile.Name, profile.MainType, profile.Language, profile.LogoSmallUrl);
}
