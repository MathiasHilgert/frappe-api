using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches;

/// <summary>What to change of a branch. What is not said stays as it is.</summary>
internal sealed record BranchChanges
{
    public BranchName? Name { get; init; }

    public BranchTypeCode? Type { get; init; }

    public IReadOnlyCollection<Service>? Offers { get; init; }

    public CurrencyCode? Currency { get; init; }

    public Locale? Language { get; init; }

    public IReadOnlyCollection<TagCode>? Tags { get; init; }

    /// <summary>What it tells of itself; nothing to tell what its business tells.</summary>
    public Change<Description> Description { get; init; }

    public ContactChanges Contact { get; init; } = new();

    public Change<Neighbourhood> Neighbourhood { get; init; }

    public Change<string> Unit { get; init; }

    public Change<string> Floor { get; init; }

    public Change<string> InsideOf { get; init; }

    /// <summary>Where the door is on the map, when its point was a little off.</summary>
    public MapPoint? Point { get; init; }

    /// <summary>Whether it says how to find the door, which only an address has.</summary>
    public bool TouchTheAddress => Unit.IsMade || Floor.IsMade || InsideOf.IsMade || Point is not null;

    // It may say where somebody lives.
    public override string ToString() => nameof(BranchChanges);
}
