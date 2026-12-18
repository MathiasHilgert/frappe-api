namespace Frappe.Geo.Application.Ports;

/// <summary>What asking for the official file of a year gave.</summary>
/// <param name="Outcome">Whether it was there.</param>
/// <param name="File">The file, when it was there and could be read.</param>
/// <param name="Source">Where it was asked for, when the answer could not be read.</param>
/// <param name="Problem">What was wrong with the answer, when it could not be read.</param>
internal sealed record OfficialFetch(OfficialFetchOutcome Outcome, OfficialFile? File, string? Source, string? Problem)
{
    public static OfficialFetch NotPublished { get; } = new(OfficialFetchOutcome.NotPublished, null, null, null);

    public static OfficialFetch NoSource { get; } = new(OfficialFetchOutcome.NoSource, null, null, null);

    public static OfficialFetch Unavailable { get; } = new(OfficialFetchOutcome.Unavailable, null, null, null);

    public static OfficialFetch Published(OfficialFile file) => new(OfficialFetchOutcome.Published, file, null, null);

    public static OfficialFetch Unreadable(string source, string problem) =>
        new(OfficialFetchOutcome.Unreadable, null, source, problem);
}
