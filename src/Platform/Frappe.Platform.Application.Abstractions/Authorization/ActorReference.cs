namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>An <see cref="Actor"/> without the name, which is personal: what may leave the work, inside a message.</summary>
/// <param name="Type">The kind of actor.</param>
/// <param name="Id">Which one, as whoever knows that kind calls it; none when the kind has no ids.</param>
public sealed record ActorReference(string Type, string? Id);
