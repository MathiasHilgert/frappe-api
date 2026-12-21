using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Sessions;

/// <summary>
/// What a session was opened on, as its owner would say it: <c>Chrome, Windows</c>. It tells one session from another
/// in a list, and nothing is decided with it: a browser says what it wants.
/// </summary>
[Personal]
internal sealed record DeviceName : IValueObject<string>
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

    private DeviceName(string value) => Value = value;

    public string Value { get; }

    /// <summary>Reads it from what a browser says of itself; none when it says nothing known.</summary>
    public static DeviceName? Of(string? userAgent)
    {
        if (userAgent is null)
            return null;

        var known = new[] { Find(Browsers, userAgent), Find(Systems, userAgent) }.OfType<string>().ToArray();
        return known.Length == 0 ? null : new(string.Join(", ", known));
    }

    public static DeviceName FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";

    private static string? Find((string Mark, string Name)[] known, string userAgent) =>
        known.FirstOrDefault(one => userAgent.Contains(one.Mark, StringComparison.Ordinal)).Name;
}
