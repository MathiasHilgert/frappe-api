using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.DeleteProfileTranslation;

/// <summary>Forgets a translation, so a machine writes that language again.</summary>
[Permission(BusinessPermissions.Edit)]
internal sealed record DeleteProfileTranslation(ProfileText Text, Locale Language) : ICommand<Result>;
