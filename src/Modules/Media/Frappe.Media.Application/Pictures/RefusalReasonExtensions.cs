using System.Diagnostics;
using Frappe.Media.Domain.Pictures;

namespace Frappe.Media.Application.Pictures;

internal static class RefusalReasonExtensions
{
    /// <summary>How the other modules and the metrics know it.</summary>
    public static string Told(this RefusalReason reason) =>
        reason switch
        {
            RefusalReason.Missing => "missing",
            RefusalReason.NotAPicture => "not_a_picture",
            RefusalReason.Unreadable => "unreadable",
            RefusalReason.TooBig => "too_big",
            RefusalReason.Failed => "failed",
            _ => throw new UnreachableException(),
        };
}
