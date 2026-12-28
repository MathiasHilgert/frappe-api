using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.TurnOffLanguages;

/// <summary>Chooses the languages a text is not translated to, in place of the ones before.</summary>
[Permission(BusinessPermissions.Edit)]
internal sealed record TurnOffLanguages(ProfileText Text, IReadOnlyList<Locale> TurnedOff) : ICommand<Result>;
