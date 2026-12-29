using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Openings;

/// <summary>How far from now it is told whether a branch is open. Nothing is loaded further ahead.</summary>
internal static class OpeningReach
{
    public const int Months = 24;
    public const string InvalidMomentCode = "branches.opening.invalid_moment";
    public const string TooFarCode = "branches.opening.too_far";

    public static readonly Error TooFar = Error.Validation(
        TooFarCode,
        $"It is told of up to {Months} months before and after today."
    );

    public static readonly Error InvalidMoment = Error.Validation(
        InvalidMomentCode,
        "A moment is written as 2026-12-24T18:00, in the hour of the branch."
    );

    /// <summary>Both are of the same clock: the one on the wall of the branch, or UTC.</summary>
    public static bool Has(DateTime now, DateTime moment) =>
        now.AddMonths(-Months) <= moment && moment <= now.AddMonths(Months);
}
