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

    /// <summary>What was repeated is counted and not in the audit yet. Each one is named in the log.</summary>
    public static Error RepetitionsUntold { get; } =
        Error.Conflict(
            "platform.persistence.repetitions_untold",
            "Some repeated entries of the audit could not be written. The next run tries again."
        );

    /// <summary>Another unit of work changed the aggregate first: its version no longer matches.</summary>
    public static Error ConcurrencyConflict { get; } =
        Error.Conflict(ConcurrencyConflictCode, "The resource was changed by someone else. Reload it and try again.");
}
