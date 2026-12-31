using Frappe.Platform.Contracts;

namespace Frappe.Branches.Contracts.Events;

/// <summary>
/// A branch needs something that its owners may not know: whoever talks with them tells them. It is told once while it
/// goes on, but a closure with no end, which is told every thirty days. It is the only event of a branch in
/// preparation.
/// </summary>
/// <param name="BranchId">The branch.</param>
/// <param name="What">
/// <c>no_contact</c>, nobody can call nor write to it; <c>no_stops_ahead</c>, a food truck goes nowhere any more;
/// <c>closed_without_end</c>, it has been closed for a month and nobody said until when; <c>long_in_preparation</c>, it
/// was begun a month ago and never put in service.
/// </param>
[Event("branches.branch.attention_needed")]
public sealed record BranchAttentionNeededV1(Guid BranchId, string What) : IIntegrationEvent;
