using Frappe.Platform.Persistence.Migrations;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// The store of the audit, in the schema of the platform. Two roles reach it. The one of the runtime hosts adds entries
/// and reads those of the tenant it works in; the auditor, which only the Jobs host is, reads them all and runs the
/// functions that end a period, empty a person or encrypt again with another key. Neither changes nor deletes a row.
/// </summary>
/// <remarks>
/// A query names <see cref="Entries"/> first. Whoever writes starts there and so does what creates or drops a period, and
/// only the same order for all lets a period end while somebody reads.
/// </remarks>
internal static class AuditSchema
{
    public const string Entries = "audit_entries";
    public const string Targets = "audit_targets";
    public const string Origins = "audit_origins";

    /// <summary>What proves the others. No policy is needed where only one role comes: the application has no right on it.</summary>
    public const string Seals = "audit_seals";

    /// <summary>The periods that ended, each signed by what ended it. It is as closed as the seals.</summary>
    public const string Ended = "audit_ended";

    /// <summary>How many months ahead the Migrator leaves ready.</summary>
    public const int MonthsAhead = 3;

    /// <summary>
    /// What proves the name and the fields of a thing, for whoever writes them and whoever checks them. The database works
    /// it out: only it knows how it writes the fields.
    /// </summary>
    public const string ContentProof =
        "sha256(target.content_salt || convert_to(jsonb_build_array(target.name, target.fields)::text, 'UTF8'))";

    // One of no tenant is nobody's to read here: it is written, and the auditor reads it.
    private const string OwnToAdd =
        "tenant_id IS NOT DISTINCT FROM nullif(current_setting('"
        + RowLevelSecurity.TenantSetting
        + "', true), '')::uuid";

    public static IReadOnlyList<string> Tables { get; } = [Entries, Targets, Origins];

    /// <summary>The functions of the auditor, as PostgreSQL names them.</summary>
    public static IReadOnlyList<string> Functions { get; } =
    [
        "audit_add_periods(integer)",
        "audit_bring_back(xid8)",
        "audit_drop_period(text, date, text)",
        "audit_erase_actor(text, text)",
        "audit_erase_tenant(uuid)",
        "audit_renew_entries(text[], timestamptz[], uuid[], text[], text[], text[], text[])",
        "audit_renew_origins(text[], timestamptz[], uuid[], text[], text[])",
        "audit_spare_periods()",
    ];

    public static IReadOnlyList<AuditPolicy> Policies { get; } =
    [
        // The seal goes by the transaction of each entry, so whoever writes it does not choose it.
        new(Entries, "own_added", IsToAdd: true, IsOfAuditor: false, OwnToAdd + " AND position = pg_current_xact_id()"),
        new(Targets, "own_added", IsToAdd: true, IsOfAuditor: false, OwnToAdd),
        new(Origins, "own_added", IsToAdd: true, IsOfAuditor: false, OwnToAdd),
        .. Tables.Select(table => new AuditPolicy(table, "all_read", IsToAdd: false, IsOfAuditor: true, "true")),
        new(Entries, "own_read", IsToAdd: false, IsOfAuditor: false, RowLevelSecurity.Predicate),
        new(Targets, "own_read", IsToAdd: false, IsOfAuditor: false, RowLevelSecurity.Predicate),
        // The address is for whoever runs the platform: the tenant reads only the device.
        new(
            Origins,
            "own_read",
            IsToAdd: false,
            IsOfAuditor: false,
            RowLevelSecurity.Predicate + " AND part = 'device'"
        ),
    ];

    public static string Statements()
    {
        using var script = typeof(AuditSchema).Assembly.GetManifestResourceStream("audit.sql")!;
        using var reader = new StreamReader(script);
        return reader.ReadToEnd();
    }
}
