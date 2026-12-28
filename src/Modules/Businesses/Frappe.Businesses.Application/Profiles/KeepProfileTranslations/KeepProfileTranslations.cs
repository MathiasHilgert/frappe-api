using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.KeepProfileTranslations;

/// <summary>Keeps what a machine made of a text on its own.</summary>
[System]
internal sealed record KeepProfileTranslations(
    BusinessId BusinessId,
    ProfileText Text,
    IReadOnlyList<MachineTranslation> Translations
) : ICommand<Result>;
