namespace Frappe.Platform.Messaging;

/// <summary>Rows of a module's outbox that one relay alone publishes, for a while.</summary>
/// <param name="Id">Whose the rows are. A relay whose claim expired finds another one on them, and changes nothing.</param>
/// <param name="Messages">What the rows hold; none when nothing waits.</param>
public sealed record OutboxClaim(Guid Id, IReadOnlyList<OutgoingMessage> Messages);
