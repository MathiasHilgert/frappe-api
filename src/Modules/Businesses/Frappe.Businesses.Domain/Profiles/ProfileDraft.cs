using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>What somebody writes of a business when they create it.</summary>
internal sealed record ProfileDraft(
    BusinessName Name,
    TypesChosen Types,
    Locale Language,
    Phrase? Phrase,
    Description? Description,
    ContactDetails Contact
);
