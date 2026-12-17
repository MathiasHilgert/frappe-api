namespace Frappe.Platform.Application.Abstractions.Notifications;

/// <summary>Where a person can be reached. Each channel brings its own kind.</summary>
public abstract record Recipient
{
    public sealed override string ToString() => "***";
}
