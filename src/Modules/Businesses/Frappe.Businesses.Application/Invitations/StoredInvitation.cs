using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Invitations;

/// <summary>An invitation as it is stored, with the little that is told of its business to whoever is not inside.</summary>
/// <param name="BusinessId">The business.</param>
/// <param name="Life">What happened to it.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Language">The language it writes in.</param>
/// <param name="MainType">What it is above all.</param>
/// <param name="TypeName">The name of that, in every language.</param>
/// <param name="LogoUrl">Where its small logo is, if it has one.</param>
/// <param name="Invitation">The invitation.</param>
internal sealed record StoredInvitation(
    BusinessId BusinessId,
    BusinessLife Life,
    string Name,
    Locale Language,
    string MainType,
    LocalizedText TypeName,
    Uri? LogoUrl,
    OwnerInvitation Invitation
)
{
    /// <summary>Whether whoever was invited may still answer. A business that is not open lets nobody in.</summary>
    public bool WaitsAt(DateTimeOffset now) => Life.State is BusinessState.Open && Invitation.WaitsAt(now);

    /// <summary>What whoever was invited is told of the business, in their language.</summary>
    public InvitedBusiness Told(ICurrentLocale current) =>
        InvitedBusiness.Of(BusinessId.Value, Name, MainType, TypeName, LogoUrl, current);

    /// <inheritdoc cref="WaitsAt"/>
    /// <param name="number">The number of the link.</param>
    /// <param name="now">The current time.</param>
    public bool IsGoodFor(int number, DateTimeOffset now) => WaitsAt(now) && Invitation.IsGoodFor(number, now);
}
