namespace Frappe.Platform.Triggers;

/// <summary>What the audit writes on its own, with no change to write it with.</summary>
public enum AuditNoticeKind
{
    /// <summary>A delicate read that is about to be answered.</summary>
    Read = 0,

    /// <summary>Somebody was not allowed to do it.</summary>
    Denied = 1,

    /// <summary>Somebody failed to come in, to go out or to prove who they are.</summary>
    FailedSession = 2,
}
