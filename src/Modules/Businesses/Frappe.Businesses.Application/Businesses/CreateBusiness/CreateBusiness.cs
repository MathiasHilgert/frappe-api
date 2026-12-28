using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.CreateBusiness;

/// <summary>Whoever is signed in creates a business and is its primary owner.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Types">What it is.</param>
/// <param name="Language">The language it writes in; none for the one they are using.</param>
/// <param name="Phrase">The line under its name.</param>
/// <param name="Description">What it tells of itself.</param>
/// <param name="Contact">How the public reaches it.</param>
[Self]
internal sealed record CreateBusiness(
    BusinessName Name,
    TypesChosen Types,
    Locale? Language,
    Phrase? Phrase,
    Description? Description,
    ContactDetails Contact
) : ICommand<Result<BusinessResponse>>;
