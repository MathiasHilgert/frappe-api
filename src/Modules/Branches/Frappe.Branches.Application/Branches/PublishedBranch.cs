using Frappe.Branches.Contracts.Data;
using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Branches;

/// <summary>Turns what the module knows of a branch into the plain values that leave it.</summary>
internal static class PublishedBranch
{
    public static BranchData Of(BranchFacts branch)
    {
        ArgumentNullException.ThrowIfNull(branch);
        return new(
            CodeOf(branch.State),
            branch.LastDay,
            branch.Name.Value,
            branch.Type.Value,
            [.. branch.Offers.Select(CodeOf)],
            branch.Country.Value,
            branch.Locality.Value,
            branch.Neighbourhood?.Value,
            branch.IsAddressPublic,
            branch.Currency.Value,
            branch.Language.Value,
            [.. branch.Tags.Select(tag => tag.Value)]
        );
    }

    /// <summary>What a way of serving is called outside the module. It never changes: others keep it.</summary>
    public static string CodeOf(Service service) =>
        service switch
        {
            Service.EatIn => "eat_in",
            Service.Pickup => "pickup",
            Service.Delivery => "delivery",
            _ => throw new ArgumentOutOfRangeException(nameof(service), service, "It has no code."),
        };

    /// <summary>The way of serving that a code is of; none when it is of no one.</summary>
    public static Service? ServiceOf(string? code) =>
        Enum.GetValues<Service>()
            .Where(service => string.Equals(CodeOf(service), code, StringComparison.Ordinal))
            .Select(service => (Service?)service)
            .FirstOrDefault();

    private static string CodeOf(BranchState state) =>
        state switch
        {
            BranchState.InPreparation => "in_preparation",
            BranchState.InService => "in_service",
            BranchState.ClosedForGood => "closed_for_good",
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "It has no code."),
        };
}
