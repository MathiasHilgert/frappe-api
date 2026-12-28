namespace Frappe.Platform.Application.Abstractions.Tenancy;

/// <summary>How the erasure of a tenant goes.</summary>
/// <param name="AskedAt">When it was asked for.</param>
/// <param name="Missing">The parts that still keep something of it.</param>
/// <param name="IsOver">Whether every part did it twice, so nothing that arrived late is left either.</param>
public sealed record TenantErasure(DateTimeOffset AskedAt, IReadOnlyList<string> Missing, bool IsOver);
