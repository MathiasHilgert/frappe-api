using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Fakes;

/// <summary>What the platform says of a run: its language, its key, the languages there are and the permissions.</summary>
internal sealed class FakeSurroundings : ICurrentLocale, IKnownLanguages, ICurrentRequestKey, IPermissionCatalog
{
    public Locale Locale { get; } = BusinessBuilder.Spanish;

    public RequestKey Key { get; set; } = new("key-1", "hash-1");

    public IReadOnlyList<PermissionDescriptor> Permissions { get; } =
    [
        new("menus.menu.view", "menus", "menu", "view"),
        new("businesses.business.view", "businesses", "business", "view"),
    ];

    public bool Has(Locale locale) => locale.Value is "es" or "en";
}
