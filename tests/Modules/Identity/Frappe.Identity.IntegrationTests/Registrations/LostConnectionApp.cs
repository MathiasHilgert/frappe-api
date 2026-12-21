namespace Frappe.Identity.IntegrationTests.Registrations;

/// <summary>A database of its own: its connections are cut on purpose.</summary>
public sealed class LostConnectionApp : IdentityApp;
