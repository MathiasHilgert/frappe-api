namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>A field before and after, as its column stores it.</summary>
internal sealed record AuditDifference(AuditField Field, object? Before, object? After)
{
    public bool IsNone =>
        (Before, After) switch
        {
            (byte[] before, byte[] after) => before.AsSpan().SequenceEqual(after),
            _ => Equals(Before, After),
        };
}
