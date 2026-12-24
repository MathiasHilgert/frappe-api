using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Sessions;

/// <summary>
/// What a session was opened on, as its owner would say it: <c>Chrome, Windows</c>. It tells one session from another
/// in a list, and nothing is decided with it: a browser says what it wants.
/// </summary>
[Personal]
internal sealed record DeviceName : IValueObject<string>
{
    private DeviceName(string value) => Value = value;

    public string Value { get; }

    /// <summary>Takes what the request says of it; none when it says nothing known.</summary>
    public static DeviceName? Of(string? device) => string.IsNullOrWhiteSpace(device) ? null : new(device);

    public static DeviceName FromStorage(string value) => new(value);

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => "***";
}
