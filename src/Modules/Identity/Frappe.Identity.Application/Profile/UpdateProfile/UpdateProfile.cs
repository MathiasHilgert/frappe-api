using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Profile.UpdateProfile;

/// <summary>Whoever is signed in changes their name or the language they are written in.</summary>
/// <param name="GivenName">Their name; <see langword="null"/> to leave it.</param>
/// <param name="FamilyName">What to do with their family name.</param>
/// <param name="Locale">Their language; <see langword="null"/> to leave it.</param>
[Self]
internal sealed record UpdateProfile(PersonName? GivenName, FamilyNameChange FamilyName, Locale? Locale)
    : ICommand<Result>;
