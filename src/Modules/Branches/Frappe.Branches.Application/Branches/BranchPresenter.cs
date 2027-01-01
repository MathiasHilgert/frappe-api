using Frappe.Branches.Application.Branches.GetBranch;
using Frappe.Branches.Application.Holidays;
using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Profiles;
using Frappe.Businesses.Contracts;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Localization;

namespace Frappe.Branches.Application.Branches;

/// <summary>Turns a branch into what one of its owners is shown.</summary>
internal sealed class BranchPresenter(ICallerPermissions caller, ICurrentLocale current, TimeProvider time)
{
    /// <summary>What the platform numbers a row with when it saves it for the first time.</summary>
    public const long FirstVersion = 1;

    /// <summary>What it lacks to be put in service. Nothing is lacking once it is closed for good.</summary>
    public static IReadOnlyList<Missing> MissingOf(WholeBranch whole, BusinessFacts business, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(whole);
        if (whole.Stored.Branch.Life.State is BranchState.ClosedForGood)
            return [];

        return ReadinessOf(whole, business, now).Missing;
    }

    /// <summary>What it has of what it needs to be put in service.</summary>
    public static Readiness ReadinessOf(WholeBranch whole, BusinessFacts business, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(whole);
        var ((branch, schedule, hasStops), profile) = whole;
        var opensSometime = hasStops
            ? schedule.StopsAhead(now).Count > 0
            : schedule.OpensFor(branch.Offers, schedule.AsTimetable(hasStops).DayOf(now));
        return new(
            hasStops,
            branch.Address is not null,
            opensSometime,
            IsReached(profile, business),
            branch.Offers.Count > 0
        );
    }

    /// <summary>Whether somebody can call or write to it, there or at its business.</summary>
    public static bool IsReached(BranchProfile profile, BusinessFacts business) =>
        profile.IsReached || business.Contact is not { Phone: null, Whatsapp: null, Email: null };

    /// <summary>All of it as it is now.</summary>
    /// <param name="whole">The branch.</param>
    /// <param name="business">What its business says.</param>
    /// <param name="names">What its city is called, and the ones of its stops, by their codes.</param>
    /// <param name="pending">The holidays that nobody said anything of.</param>
    /// <param name="versions">The ones it has, or is about to be saved with.</param>
    public BranchResponse Present(
        WholeBranch whole,
        BusinessFacts business,
        IReadOnlyDictionary<string, string> names,
        IReadOnlyList<ShownPendingHoliday> pending,
        (long Branch, long Profile, long Schedule) versions
    )
    {
        var (stored, profile) = whole;
        var branch = stored.Branch;
        var now = time.GetUtcNow();
        var opening = ShownOpening.At(stored, business.IsActive, now, pending);
        var state = branch.Life.StateOn(opening.BusinessDay);
        return new(
            branch.Id.Value,
            state,
            business.IsActive,
            branch.Name.Value,
            branch.Type.Value,
            branch.Offers,
            branch.Country.Value,
            new(branch.Locality.Value, names[branch.Locality.Value]),
            branch.Neighbourhood?.Value,
            ShownAddress.Of(branch.Address),
            branch.IsAddressPublic,
            branch.Currency.Value,
            new(
                profile.Language.Value,
                ShownDescription.Of(profile.Description, business.Description, current),
                [.. profile.Tags.Select(tag => tag.Value)],
                ContactOf(profile, business.Contact),
                versions.Profile
            ),
            MissingOf(whole, business, now),
            branch.LastDay,
            branch.ClosingReason?.Value,
            opening,
            ShownSchedule.Of(stored.Schedule, names, now, versions.Schedule),
            pending,
            [.. BranchPermissions.All.Where(permission => MayUse(permission, state, business))],
            versions.Branch
        );
    }

    private static BranchContact ContactOf(BranchProfile profile, BusinessContact business)
    {
        return new(
            Piece(profile.Phone?.Value, business.Phone),
            Piece(profile.Whatsapp?.Value, business.Whatsapp),
            Piece(profile.Email?.Value, business.Email),
            Piece(profile.Website?.Value, business.Website),
            Piece(profile.Instagram?.Value, business.Instagram),
            Piece(profile.Facebook?.Value, business.Facebook),
            Piece(profile.Tiktok?.Value, business.Tiktok),
            Piece(profile.X?.Value, business.X)
        );

        static ContactPiece? Piece(string? own, string? inherited) =>
            (own ?? inherited) is { } value ? new(value, IsInherited: own is null) : null;
    }

    /// <summary>
    /// One that is closed for good is only looked at and opened again, and so is any while its business does not work.
    /// </summary>
    private bool MayUse(string permission, BranchState state, BusinessFacts business) =>
        caller.Hold(permission)
        && (
            permission is BranchPermissions.View
            || (business.IsActive && (state is not BranchState.ClosedForGood || permission is BranchPermissions.Close))
        );
}
