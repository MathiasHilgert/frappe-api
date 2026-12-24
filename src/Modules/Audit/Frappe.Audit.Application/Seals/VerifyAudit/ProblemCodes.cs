using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Application.Abstractions.Auditing;

namespace Frappe.Audit.Application.Seals.VerifyAudit;

/// <summary>What each problem is called outside. It is written here and not taken from the name of a constant.</summary>
internal static class ProblemCodes
{
    public const string Restored = "restored";
    public const string Before = "before";

    public static BrokenSeal Of(AuditSealProblem problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        return new(new(problem.Run), CodeOf(problem.Kind), problem.Detail);
    }

    private static string CodeOf(AuditSealProblemKind kind) =>
        kind switch
        {
            AuditSealProblemKind.Missing => "missing",
            AuditSealProblemKind.Signature => "signature",
            AuditSealProblemKind.Chain => "chain",
            AuditSealProblemKind.Count => "count",
            AuditSealProblemKind.Content => "content",
            AuditSealProblemKind.Personal => "personal",
            AuditSealProblemKind.Emptied => "emptied",
            AuditSealProblemKind.Unreadable => "unreadable",
            AuditSealProblemKind.CopyMissing => "copy_missing",
            AuditSealProblemKind.CopyDiffers => "copy_differs",
            AuditSealProblemKind.CopyAhead => "copy_ahead",
            AuditSealProblemKind.Dated => "dated",
            AuditSealProblemKind.Unsealed => "unsealed",
            AuditSealProblemKind.Restored => Restored,
            AuditSealProblemKind.Before => Before,
            AuditSealProblemKind.Hidden => "hidden",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "It has no code."),
        };
}
