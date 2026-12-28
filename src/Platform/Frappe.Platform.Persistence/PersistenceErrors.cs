using Frappe.Platform.Primitives;

namespace Frappe.Platform.Persistence;

public static class PersistenceErrors
{
    public const string ConcurrencyConflictCode = "platform.persistence.concurrency_conflict";

    /// <summary>Stored personal values that no configured key decrypts. They are named in the log.</summary>
    public static Error PersonalDataUnreadable { get; } =
        Error.Conflict(
            "platform.persistence.personal_data_unreadable",
            "Some personal values cannot be decrypted with any configured key."
        );

    /// <summary>Somebody held a row for so long that its personal value still has an older key.</summary>
    public static Error PersonalDataHeld { get; } =
        Error.Conflict(
            "platform.persistence.personal_data_held",
            "Some personal values still have an older key: their rows were being changed. The next run renews them."
        );

    /// <summary>A tenant that was erased still has rows somewhere. Each one is named in the log.</summary>
    public static Error TenantNotEmptied { get; } =
        Error.Conflict(
            "platform.persistence.tenant_not_emptied",
            "A module still keeps something of a tenant that was erased. The next run tries again."
        );

    /// <summary>What was repeated is counted and not in the audit yet. Each one is named in the log.</summary>
    public static Error RepetitionsUntold { get; } =
        Error.Conflict(
            "platform.persistence.repetitions_untold",
            "Some repeated entries of the audit could not be written. The next run tries again."
        );

    /// <summary>The database was restored from a dump: its transactions count again, and nothing it says of them is known.</summary>
    public static Error AuditChainWentBack { get; } =
        Error.Conflict(
            "platform.audit.chain_went_back",
            "The transactions count again: this database was restored from a dump. Stop the hosts and run start-audit-again."
        );

    /// <summary>There is no reason to start again, and it would leave the older seals with nothing to be compared with.</summary>
    public static Error AuditChainIsWhole { get; } =
        Error.Conflict(
            "platform.audit.chain_is_whole",
            "The seals of the audit go on where they were: nothing went back."
        );

    /// <summary>Somebody is writing. What they write would be in no seal.</summary>
    public static Error AuditInUse { get; } =
        Error.Conflict("platform.audit.in_use", "Somebody is writing in the database: stop every host first.");

    /// <summary>The last seal is not signed with this key, or it was changed: whatever it says would be signed again.</summary>
    public static Error AuditSealUnreadable { get; } =
        Error.Conflict(
            "platform.audit.seal_unreadable",
            "The last seal of the audit is not as it was signed. Run verify-audit, and put it back from its copy."
        );

    /// <summary>Another unit of work changed the aggregate first: its version no longer matches.</summary>
    public static Error ConcurrencyConflict { get; } =
        Error.Conflict(ConcurrencyConflictCode, "The resource was changed by someone else. Reload it and try again.");
}
