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

    /// <summary>Another unit of work changed the aggregate first: its version no longer matches.</summary>
    public static Error ConcurrencyConflict { get; } =
        Error.Conflict(ConcurrencyConflictCode, "The resource was changed by someone else. Reload it and try again.");
}
