using Frappe.Platform.Domain;

namespace Frappe.Branches.Application.Ports;

/// <summary>
/// What a translator has to know of a text, in the language of the text: without it a machine guesses. It comes from a
/// file that somebody reviewed.
/// </summary>
internal interface ITextContext
{
    /// <summary>What the description of a branch is.</summary>
    LocalizedText Description { get; }

    /// <summary>What stands before the type of the branch.</summary>
    LocalizedText TypeOfBranch { get; }
}
