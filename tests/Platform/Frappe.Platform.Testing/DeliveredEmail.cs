namespace Frappe.Platform.Testing;

/// <summary>An email as it reached the inbox.</summary>
public sealed record DeliveredEmail(string From, string Subject, string Text);
