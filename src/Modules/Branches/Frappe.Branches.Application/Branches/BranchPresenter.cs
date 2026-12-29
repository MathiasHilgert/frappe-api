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

        return new Readiness(
            stored.HasStops,
            stored.Branch.Address is not null,
            OpensSometime: false,
            IsReached(stored.Branch, business),
            stored.Branch.Offers.Count > 0
        ).Missing;
    }

    /// <summary>Whether somebody can call or write to it, there or at its business.</summary>
    public static bool IsReached(Branch branch, BusinessFacts business) =>
        branch is not { Phone: null, Whatsapp: null, Email: null }
        || business.Contact is not { Phone: null, Whatsapp: null, Email: null };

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
            branch.Neighbourhood?.Value,
            ShownAddress.Of(branch.Address),
            branch.IsAddressPublic,
            stored.Schedule.Zone.Value,
            branch.Currency.Value,
            branch.Language.Value,
            [.. branch.Tags.Select(tag => tag.Value)],
            ContactOf(branch, business.Contact),
            MissingOf(stored, business),
            [.. BranchPermissions.All.Where(permission => MayUse(permission, business))],
            version
        );
    }

    private static BranchContact ContactOf(Branch branch, BusinessContact business)
    {
        return new(
            Piece(branch.Phone?.Value, business.Phone),
            Piece(branch.Whatsapp?.Value, business.Whatsapp),
            Piece(branch.Email?.Value, business.Email),
            Piece(branch.Website?.Value, business.Website),
            Piece(branch.Instagram?.Value, business.Instagram),
            Piece(branch.Facebook?.Value, business.Facebook),
            Piece(branch.Tiktok?.Value, business.Tiktok),
            Piece(branch.X?.Value, business.X)
        );

        static ContactPiece? Piece(string? own, string? inherited) =>
            (own ?? inherited) is { } value ? new(value, IsInherited: own is null) : null;
    }

    /// <summary>While its business does not work, a branch is only looked at.</summary>
    private bool MayUse(string permission, BusinessFacts business) =>
        caller.Hold(permission) && (business.IsActive || permission is BranchPermissions.View);
}
