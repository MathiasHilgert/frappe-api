namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>What erasing somebody from the audit did.</summary>
/// <param name="Entries">How many entries are theirs.</param>
/// <param name="IsWhole">
/// Whether nothing of them is left. Something repeated that waits to be told, and that no key of this host reads, may name
/// them: it is told or given up within two days, and erasing again after that leaves nothing.
/// </param>
public sealed record AuditErasure(long Entries, bool IsWhole);
