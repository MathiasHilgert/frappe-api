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
}
