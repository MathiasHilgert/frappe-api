using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Ports;

/// <summary>
/// What a translator has to know of a text, in the language of the text: without it a machine guesses. It comes from a file
/// that somebody reviewed.
/// </summary>
internal interface ITextContext
{
    /// <summary>What stands before the types of the business.</summary>
    LocalizedText TypeOfBusiness { get; }

    /// <summary>What the text is.</summary>
    LocalizedText KindOf(ProfileText text);
}
