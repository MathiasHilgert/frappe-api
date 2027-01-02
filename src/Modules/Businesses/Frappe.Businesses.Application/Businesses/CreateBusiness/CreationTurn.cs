using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.CreateBusiness;

/// <summary>What somebody who creates a business finds when it is their turn.</summary>
/// <param name="Limit">Of how many they may be the primary owner.</param>
/// <param name="PrimaryOf">Of how many they are.</param>
/// <param name="Again">
/// What a request that was sent before is answered with: the business it created, or why it is not. None for a new one.
/// </param>
/// <param name="At">When it was their turn: what is created starts then.</param>
internal sealed record CreationTurn(int Limit, int PrimaryOf, Result<StoredBusiness>? Again, DateTimeOffset At)
{
    public bool IsFull => PrimaryOf >= Limit;
}
