namespace Frappe.Audit.IntegrationTests.Seals;

/// <summary>A database of its own again: a seal covers the entries of every test, and other tests touch theirs.</summary>
public sealed class SealsApp : AuditJobsApp
{
    public new const string Key = "Seals";
}
