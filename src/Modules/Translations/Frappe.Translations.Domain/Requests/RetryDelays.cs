namespace Frappe.Translations.Domain.Requests;

/// <summary>How long to wait before asking again: more each time, and an hour at last.</summary>
internal static class RetryDelays
{
    private static readonly TimeSpan[] First =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(30),
    ];

    private static readonly TimeSpan Longest = TimeSpan.FromHours(1);

    private static readonly TimeSpan Room = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The wait for room to call: what was told, and up to half a minute more, so all that wait do not come back at once.
    /// </summary>
    public static TimeSpan ForRoom(TimeSpan told, byte seed) => told + (Room * seed / byte.MaxValue);

    /// <summary>The wait after one more try with no answer.</summary>
    /// <param name="attempt">Which one failed: 1 is the first.</param>
    /// <param name="seed">
    /// Any number of the request. It moves the delay by up to a fifth, so what failed together does not come back together.
    /// </param>
    public static TimeSpan After(int attempt, byte seed)
    {
        var delay = attempt <= First.Length ? First[Math.Max(attempt, 1) - 1] : Longest;
        return delay + (delay * 0.2 * seed / byte.MaxValue);
    }
}
