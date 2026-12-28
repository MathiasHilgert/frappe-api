using Frappe.Media.Domain.Pictures;

namespace Frappe.Media.Application.Ports;

/// <summary>What came of preparing a picture.</summary>
/// <param name="Inline">The small PNG in base 64, when it was asked for and it is ready.</param>
/// <param name="Refused">Why it cannot be used; none when it is ready.</param>
internal sealed record Preparation(string? Inline, RefusalReason? Refused)
{
    public static Preparation Ready(string? inline) => new(inline, Refused: null);

    public static Preparation Refuse(RefusalReason reason) => new(Inline: null, reason);
}
