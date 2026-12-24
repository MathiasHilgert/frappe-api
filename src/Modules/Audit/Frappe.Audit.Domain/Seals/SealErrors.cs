using Frappe.Platform.Primitives;

namespace Frappe.Audit.Domain.Seals;

internal static class SealErrors
{
    public const string CopyAheadCode = "audit.seal.copy_ahead";
    public const string NotYetCode = "audit.seal.not_yet";
    public const string CopyDiffersCode = "audit.seal.copy_differs";

    /// <summary>Of a seal that is not there nobody can say that it holds.</summary>
    public static Error NotYet(long number, long last) =>
        Error.NotFound(NotYetCode, $"There is no seal {number} yet: the last one is {last}.");

    /// <summary>The database lost the seal: it was taken back to an earlier moment, or somebody took the last ones away.</summary>
    public static Error CopyAhead(long number) =>
        Error.Conflict(
            CopyAheadCode,
            $"There is a copy of the seal {number}, and the database does not have it. If it was restored, stop the hosts and run start-audit-again."
        );

    /// <summary>
    /// There is another seal with its number outside. The database was taken back to an earlier moment, or somebody made one
    /// of the two.
    /// </summary>
    public static Error CopyDiffers(long number) =>
        Error.Conflict(CopyDiffersCode, $"Outside the database there is another seal {number}. Run verify-audit.");
}
