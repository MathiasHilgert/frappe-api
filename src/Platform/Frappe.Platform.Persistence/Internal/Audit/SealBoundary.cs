namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>What a seal says of when transactions were: one from <paramref name="Next"/> on is of after it.</summary>
/// <param name="Next">The next transaction there would be.</param>
/// <param name="At">When it was made.</param>
internal sealed record SealBoundary(ulong Next, DateTimeOffset At);
