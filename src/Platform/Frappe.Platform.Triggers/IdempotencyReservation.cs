namespace Frappe.Platform.Triggers;

/// <summary>What the store answered to a reservation.</summary>
/// <param name="State">Whether the key is held, and if not, why.</param>
/// <param name="Response">The stored response of a completed key.</param>
public readonly record struct IdempotencyReservation(IdempotencyState State, IdempotentResponse? Response = null);
