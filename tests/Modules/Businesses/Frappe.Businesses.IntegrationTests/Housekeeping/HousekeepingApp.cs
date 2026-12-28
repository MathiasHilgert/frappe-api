namespace Frappe.Businesses.IntegrationTests.Housekeeping;

/// <summary>A database of its own: the job deletes what other tests may be about to use.</summary>
public sealed class HousekeepingApp : BusinessesApp;
