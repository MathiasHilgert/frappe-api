using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Options;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Profiles;

/// <summary>What to change of what a branch tells of itself. What is not said stays as it is.</summary>
internal sealed record BranchProfileChanges
{
    public Locale? Language { get; init; }

    /// <summary>What it tells of itself; nothing to tell what its business tells.</summary>
    public Change<Description> Description { get; init; }

    public IReadOnlyCollection<TagCode>? Tags { get; init; }

    public ContactChanges Contact { get; init; } = new();

    // It may have the telephone of a person.
    public override string ToString() => nameof(BranchProfileChanges);
}
