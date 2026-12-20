using Frappe.Platform.Persistence.Internal.Messaging;

namespace Frappe.Platform.Persistence.Migrations;

/// <summary>The row-level security every tenant-owned table gets.</summary>
public static class RowLevelSecurity
{
    /// <summary>The name of the tenant policy.</summary>
    public const string Policy = "tenant_isolation";

    /// <summary>The transaction-local setting that holds the tenant of the unit of work.</summary>
    public const string TenantSetting = "app.tenant_id";

    /// <summary>
    /// The policy's predicate. With no tenant set the setting is NULL or, on a pooled connection that once had
    /// one, an empty string: both compare as NULL, so the policy denies every row.
    /// </summary>
    public const string Predicate = "tenant_id = nullif(current_setting('app.tenant_id', true), '')::uuid";

    /// <summary>
    /// Tables of a module schema that are read across tenants and carry no tenant policy: the migrations history
    /// and the platform's outbox and inbox, which hold the tenant as data. Besides
    /// them, only a table its configuration declares global is exempt.
    /// </summary>
    public static IReadOnlySet<string> ExemptTables { get; } =
        new HashSet<string>([ModuleDbContextFactory.HistoryTable, .. MessagingTables.All], StringComparer.Ordinal);
}
