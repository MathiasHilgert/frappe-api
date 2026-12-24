namespace Frappe.Platform.Http;

/// <summary>
/// What a request was made on, as whoever holds it would say it: <c>Chrome, Windows</c>. It tells one from another in a
/// list, and nothing is decided with it: a browser says what it wants.
/// </summary>
public static class RequestDevice
{
    // The order matters: Edge and Opera also say Chrome, and Chrome also says Safari.
    private static readonly (string Mark, string Name)[] Browsers =
    [
        ("Edg", "Edge"),
        ("OPR/", "Opera"),
        ("SamsungBrowser/", "Samsung Internet"),
        ("Firefox/", "Firefox"),
        ("FxiOS/", "Firefox"),
        ("Chrome/", "Chrome"),
        ("CriOS/", "Chrome"),
        ("Safari/", "Safari"),
    ];

    // An iPhone also says Mac OS X, and an Android phone also says Linux.
    private static readonly (string Mark, string Name)[] Systems =
    [
        ("iPhone", "iPhone"),
        ("iPad", "iPad"),
        ("Android", "Android"),
        ("Windows", "Windows"),
        ("Mac OS X", "macOS"),
        ("CrOS", "ChromeOS"),
        ("Linux", "Linux"),
    ];

    /// <summary>Reads it from what a browser says of itself; none when it says nothing known.</summary>
    /// <param name="userAgent">The <c>User-Agent</c> of the request.</param>
    public static string? Of(string? userAgent)
    {
        if (userAgent is null)
            return null;

        var known = new[] { Find(Browsers, userAgent), Find(Systems, userAgent) }.OfType<string>().ToArray();
        return known.Length == 0 ? null : string.Join(", ", known);
    }

    private static string? Find((string Mark, string Name)[] known, string userAgent) =>
        known.FirstOrDefault(one => userAgent.Contains(one.Mark, StringComparison.Ordinal)).Name;
}
