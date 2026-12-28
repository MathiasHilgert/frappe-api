using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Fakes;

/// <summary>What the platform says of a run: its language, its key, the languages there are and the permissions.</summary>
internal sealed class FakeSurroundings
    : ICurrentLocale,
        INewTenantLocale,
        IKnownLanguages,
        ICurrentRequestKey,
        IPermissionCatalog
{
    public Locale Locale { get; private set; } = BusinessBuilder.Spanish;

    public RequestKey Key { get; set; } = new("key-1", "hash-1");

    public IReadOnlyList<PermissionDescriptor> Permissions { get; } =
    [
        new("menus.menu.view", "menus", "menu", "view", IsToLook: true),
        new("menus.menu.edit", "menus", "menu", "edit", IsToLook: false),
        new("businesses.business.view", "businesses", "business", "view", IsToLook: true),
        new(BusinessPermissions.Close, "businesses", "business", "close", IsToLook: false),
        new(BusinessPermissions.Reopen, "businesses", "business", "reopen", IsToLook: false),
        new(BusinessPermissions.InviteOwners, "businesses", "owner", "invite", IsToLook: false),
        new(BusinessPermissions.ViewInvitations, "businesses", "owner_invitation", "view", IsToLook: true),
        new(BusinessPermissions.OfferTransfer, "businesses", "ownership_transfer", "offer", IsToLook: false),
        new(BusinessPermissions.AnswerTransfer, "businesses", "ownership_transfer", "answer", IsToLook: false),
        new(BusinessPermissions.Leave, "businesses", "owner", "leave", IsToLook: false),
    ];

    public IReadOnlyCollection<Locale> Read { get; } =
    [Locale.Create("es").Value, Locale.Create("en").Value, Locale.Create("fr").Value];

    public void Settle(Locale tenant) => Locale = tenant;

    public bool Has(Locale locale) => locale.Value is "es" or "en" or "fr" or "fr-CA";

    public bool IsRead(Locale locale) => Read.Contains(locale);
}
