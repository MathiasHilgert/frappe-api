using Frappe.Branches.Application.Branches.GetBranch;
using Frappe.Branches.Domain.Branches;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Branches.Application.Branches;

/// <summary>Turns a branch into what one of its owners is shown.</summary>
internal sealed class BranchPresenter(ICallerPermissions caller)
{
    /// <summary>What the platform numbers a row with when it saves it for the first time.</summary>
    public const long FirstVersion = 1;

    /// <summary>What it lacks to be put in service. Nothing is lacking once it is closed for good.</summary>
    public static IReadOnlyList<Missing> MissingOf(StoredBranch stored, BusinessFacts business)
    {
        if (stored.Branch.Life.State is BranchState.ClosedForGood)
            return [];

        var isReached = business.Contact is not { Phone: null, Whatsapp: null, Email: null };
        return new Readiness(
            stored.HasStops,
            HasAddress: false,
            OpensSometime: false,
            isReached,
            stored.Branch.Offers.Count > 0
        ).Missing;
    }

    public BranchResponse Present(StoredBranch stored, BusinessFacts business, NamedLocality locality, long version)
    {
        var branch = stored.Branch;
        return new(
            branch.Id.Value,
            branch.Life.State,
            business.IsActive,
            branch.Name.Value,
            branch.Type.Value,
            branch.Offers,
            branch.Country.Value,
            locality,
            branch.IsAddressPublic,
            stored.Schedule.Zone.Value,
            branch.Currency.Value,
            branch.Language.Value,
            [.. branch.Tags.Select(tag => tag.Value)],
            MissingOf(stored, business),
            [.. BranchPermissions.All.Where(permission => MayUse(permission, business))],
            version
        );
    }

    /// <summary>While its business does not work, a branch is only looked at.</summary>
    private bool MayUse(string permission, BusinessFacts business) =>
        caller.Hold(permission) && (business.IsActive || permission is BranchPermissions.View);
}
