namespace Frappe.Platform.Triggers;

/// <summary>Where a person asked for something from. It is personal data, and only the audit keeps it.</summary>
/// <param name="Address">The address, or its network.</param>
/// <param name="Device">What they are on, as they would say it: <c>Chrome, Android</c>.</param>
public sealed record TriggerSource(string? Address, string? Device)
{
    // It says where a person is: it never appears in a log or a debugger string.
    public override string ToString() => "***";
}
