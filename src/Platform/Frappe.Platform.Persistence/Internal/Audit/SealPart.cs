namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>The entries of a stream and a month that a seal covers.</summary>
/// <param name="Stream">Their stream.</param>
/// <param name="Month">The first day of the month, in UTC.</param>
/// <param name="Entries">How many.</param>
/// <param name="Digest">SHA-256 of the digests of each one, by its transaction and its id, in base 64.</param>
internal sealed record SealPart(string Stream, DateOnly Month, long Entries, string Digest);
