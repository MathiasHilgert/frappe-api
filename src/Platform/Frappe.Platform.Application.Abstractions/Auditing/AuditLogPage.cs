namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>A page of the audit.</summary>
/// <param name="Entries">Its entries, the newest first.</param>
/// <param name="NextCursor">What asks for the next one; <see langword="null"/> on the last.</param>
/// <param name="FollowsAnother">
/// Whether it goes on from a page the same person was given a while ago with the same filter. It is checked, not said by
/// the caller.
/// </param>
public sealed record AuditLogPage(IReadOnlyList<AuditLogEntry> Entries, string? NextCursor, bool FollowsAnother);
