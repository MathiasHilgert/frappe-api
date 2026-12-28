using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>What changes of a profile. What is not said stays as it is.</summary>
internal sealed record ProfileChanges
{
    public BusinessName? Name { get; init; }

    public BusinessTypeCode? MainType { get; init; }

    /// <summary>All the other types there will be, in place of the ones there are.</summary>
    public IReadOnlyList<BusinessTypeCode>? OtherTypes { get; init; }

    /// <summary>
    /// The language the business writes in from now on. What it wrote before stays in the language it was written in,
    /// unless it comes again with this change.
    /// </summary>
    public Locale? Language { get; init; }

    public Change<Phrase> Phrase { get; init; }

    public Change<Description> Description { get; init; }

    /// <summary>The picture of the new logo; none to have no logo.</summary>
    public Change<PictureId> Logo { get; init; }

    public ContactChanges Contact { get; init; } = new();
}
