namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>One row-level security policy of the audit.</summary>
/// <param name="Table">The table.</param>
/// <param name="Name">Its name, unique in the table.</param>
/// <param name="IsToAdd">Whether it is about adding rows, and not about reading them.</param>
/// <param name="IsOfAuditor">Whether it is of the auditor role, and not of the one of the runtime hosts.</param>
/// <param name="Predicate">Which rows it lets through.</param>
internal sealed record AuditPolicy(string Table, string Name, bool IsToAdd, bool IsOfAuditor, string Predicate)
{
    /// <summary>The statement that creates it on a table, which may be a reference one.</summary>
    public string CreateOn(string table, string name, string role) =>
        IsToAdd
            ? $"CREATE POLICY {name} ON {table} FOR INSERT TO {role} WITH CHECK ({Predicate})"
            : $"CREATE POLICY {name} ON {table} FOR SELECT TO {role} USING ({Predicate})";
}
