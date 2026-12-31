namespace Frappe.Branches.Contracts.Data;

/// <summary>
/// A pause, or an opening outside the hours. It ends by itself, and nobody tells it then. Of several that are on at
/// once for a way of serving, its own and the ones of the whole branch, the one that began last wins: an opening goes
/// on when the pause over it ends.
/// </summary>
/// <param name="Id">What tells it from another.</param>
/// <param name="Service"><c>eat_in</c>, <c>pickup</c> or <c>delivery</c>; none for the whole branch.</param>
/// <param name="IsOpen">Whether it opens. If not, it pauses.</param>
/// <param name="From">Since when.</param>
/// <param name="Until">When it ends.</param>
public sealed record LiveData(Guid Id, string? Service, bool IsOpen, DateTimeOffset From, DateTimeOffset Until);
