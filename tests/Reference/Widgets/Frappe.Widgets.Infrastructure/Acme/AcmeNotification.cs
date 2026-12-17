namespace Frappe.Widgets.Infrastructure.Acme;

/// <summary>What Acme sends. It never leaves this adapter.</summary>
/// <param name="Event">What happened, in Acme's words.</param>
/// <param name="Reference">The external reference the module gave Acme: <c>&lt;tenant&gt;:&lt;widget&gt;</c>.</param>
internal sealed record AcmeNotification(string? Event, string? Reference);
