using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;

namespace Frappe.Businesses.Application.Businesses;

/// <summary>Turns a business into what one of its owners is shown, in their language.</summary>
internal sealed class BusinessPresenter(IPermissionCatalog catalog, ICurrentLocale current)
{
    /// <summary>What the platform numbers a row with when it saves it for the first time.</summary>
    private const long FirstVersion = 1;

    public BusinessResponse Present(StoredBusiness stored) =>
        Present(
            stored.Life,
            stored.Role,
            PermissionsOf(stored.Role, stored.IsOfferedToThem, stored.Life.State),
            stored.TransferOffer,
            stored.Profile,
            stored.Profile.Version,
            code => stored.TypeNames[code.Value].For(current.Reader, current.Locale)
        );

    /// <summary>One that is being born, for whoever creates it. It has no version until it is saved.</summary>
    public BusinessResponse PresentNew(Business business, Profile profile, Func<BusinessTypeCode, string> nameOf) =>
        Present(
            business.Life,
            OwnerRole.PrimaryOwner,
            PermissionsOf(OwnerRole.PrimaryOwner, isOffered: false, business.Life.State),
            offer: null,
            profile,
            FirstVersion,
            nameOf
        );

    private static PublicContact ContactOf(Profile profile) =>
        new(
            profile.Phone?.Value,
            profile.Whatsapp?.Value,
            profile.Email?.Value,
            profile.Website?.Value,
            profile.Instagram is { } instagram ? new(instagram.Value, instagram.Link) : null,
            profile.Facebook is { } facebook ? new(facebook.Value, facebook.Link) : null,
            profile.Tiktok is { } tiktok ? new(tiktok.Value, tiktok.Link) : null,
            profile.X is { } x ? new(x.Value, x.Link) : null
        );

    /// <summary>
    /// What an owner may do: everything but what is of the primary one, and only look and leave while the business is closing
    /// or suspended. Whoever it is offered to may answer.
    /// </summary>
    private IReadOnlyList<string> PermissionsOf(OwnerRole role, bool isOffered, BusinessState state) =>
        [
            .. catalog
                .Permissions.Where(permission =>
                    BusinessPermissions.AreFor(role, isOffered, permission.Name)
                    && (
                        state is BusinessState.Open
                        || permission.IsToLook
                        || BusinessPermissions.AreAlwaysGood(permission.Name)
                    )
                )
                .Select(permission => permission.Name)
                .Order(StringComparer.Ordinal),
        ];

    private BusinessResponse Present(
        BusinessLife life,
        OwnerRole role,
        IReadOnlyList<string> permissions,
        OwnershipTransferOffer? offer,
        Profile profile,
        long version,
        Func<BusinessTypeCode, string> nameOf
    )
    {
        return new(
            profile.Id.Value,
            life.State,
            life.ClosesOn,
            role,
            permissions,
            offer is null ? null : new(offer.PersonId.Value, offer.ExpiresAt),
            new(
                profile.Name.Value,
                Named(profile.MainType),
                [.. profile.OtherTypes.Select(Named)],
                profile.Language.Value,
                ReadText.Of(profile.Phrase, current),
                ReadText.Of(profile.Description, current),
                ContactOf(profile)
            ),
            version
        );

        NamedType Named(BusinessTypeCode code) => new(code.Value, nameOf(code));
    }
}
