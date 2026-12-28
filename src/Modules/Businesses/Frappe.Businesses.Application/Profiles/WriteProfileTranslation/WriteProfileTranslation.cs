using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.WriteProfileTranslation;

/// <summary>Writes a text of the profile in another language. No machine replaces it.</summary>
[Permission(BusinessPermissions.Edit)]
internal sealed record WriteProfileTranslation(ProfileText Text, Locale Language, TranslatableText Translation)
    : ICommand<Result>;
