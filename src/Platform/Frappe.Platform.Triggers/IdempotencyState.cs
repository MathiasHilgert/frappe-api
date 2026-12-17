namespace Frappe.Platform.Triggers;

public enum IdempotencyState
{
    /// <summary>The key is now held by this run.</summary>
    Held = 0,

    /// <summary>Another run holds the key and its lease has not expired.</summary>
    InProgress = 1,

    /// <summary>A run with this key completed; its response is replayed.</summary>
    Completed = 2,

    /// <summary>The key was used with a different request.</summary>
    Mismatch = 3,
}
