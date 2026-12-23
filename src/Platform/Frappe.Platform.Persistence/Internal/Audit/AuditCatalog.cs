using System.Globalization;
using System.Reflection;
using System.Resources;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Domain;
using Frappe.Platform.Modules;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// Reads from each module the texts of what it audits, in its <c>AuditTexts.resx</c>, and the permission each aggregate
/// names.
/// </summary>
internal sealed class AuditCatalog(IEnumerable<ModuleDescriptor> modules) : IAuditCatalog
{
    private const string Suffix = "AuditTexts.resources";

    private readonly Lazy<Dictionary<string, ResourceManager[]>> _texts = new(() =>
        modules.ToDictionary(module => module.Name, TextsOf, StringComparer.Ordinal)
    );

    private readonly Lazy<Dictionary<string, string>> _permissions = new(() =>
        modules.SelectMany(PermissionsOf).ToDictionary(StringComparer.Ordinal)
    );

    public string TextOfAction(string action, Locale locale) => Find(action, "action", field: null, locale) ?? action;

    public string TextOfTarget(string type, Locale locale) => Find(type, "resource", field: null, locale) ?? type;

    public string TextOfField(string type, string field, Locale locale) => Find(type, "field", field, locale) ?? field;

    public string? PermissionFor(string type) => _permissions.Value.GetValueOrDefault(type);

    private static ResourceManager[] TextsOf(ModuleDescriptor module) =>
        [
            .. module.Assemblies.SelectMany(assembly =>
                assembly
                    .GetManifestResourceNames()
                    .Where(name => name.EndsWith(Suffix, StringComparison.Ordinal))
                    .Select(name => new ResourceManager(name[..^".resources".Length], assembly))
            ),
        ];

    private static IEnumerable<KeyValuePair<string, string>> PermissionsOf(ModuleDescriptor module) =>
        from assembly in module.Assemblies
        from type in assembly.GetTypes()
        where typeof(IAggregateRoot).IsAssignableFrom(type)
        let permission = type.GetCustomAttribute<AuditReadByAttribute>(inherit: false)?.Permission
        where permission is not null
        select KeyValuePair.Create(AuditActions.TypeNameOf(module.Name, type.Name), permission);

    /// <summary>A code is <c>module.name</c>, and its text is under <c>what.name</c> in the files of the module.</summary>
    private string? Find(string code, string what, string? field, Locale locale)
    {
        ArgumentNullException.ThrowIfNull(locale);
        if (code.Split('.', 2) is not [var module, var name] || !_texts.Value.TryGetValue(module, out var files))
            return null;

        var key = field is null ? $"{what}.{name}" : $"{what}.{name}.{field}";
        var culture = CultureInfo.GetCultureInfo(locale.Value);
        return files.Select(file => file.GetString(key, culture)).FirstOrDefault(text => text is not null);
    }
}
