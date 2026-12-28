using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Creations;

/// <summary>
/// How many businesses somebody may be the primary owner of. Its row is held while they create one, so two at the same
/// time take turns.
/// </summary>
[NotAudited(
    "Creating a business holds the row and changes nothing. Whoever raises the limit is in the audit by their command."
)]
internal sealed class CreationLimit
{
    /// <summary>What everybody has until whoever runs the platform raises it.</summary>
    public const int Default = 10;

    private CreationLimit(PersonId personId, int? raisedTo)
    {
        PersonId = personId;
        RaisedTo = raisedTo;
    }

    public PersonId PersonId { get; private set; }

    /// <summary>None for whoever has the one of everybody.</summary>
    public int? RaisedTo { get; private set; }
}
