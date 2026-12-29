using Frappe.Audit.Infrastructure;
using Frappe.Branches.Infrastructure;
using Frappe.Businesses.Infrastructure;
using Frappe.Geo.Infrastructure;
using Frappe.Identity.Infrastructure;
using Frappe.Media.Infrastructure;
using Frappe.Platform.Modules;
using Frappe.Translations.Infrastructure;

namespace Frappe.Hosting.Modules;

/// <summary>The one explicit list of modules every host loads. <c>frappe new module</c> adds the line.</summary>
public static class FrappeModules
{
    public static IReadOnlyList<IModule> All { get; } =
    [
        new GeoModule(),
        new IdentityModule(),
        new AuditModule(),
        new TranslationsModule(),
        new BusinessesModule(),
        new MediaModule(),
        new BranchesModule(),
    ];
}
