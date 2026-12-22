namespace Frappe.Platform.Triggers;

public enum TriggerStatus
{
    /// <summary>The body succeeded and its unit of work was committed.</summary>
    Succeeded = 0,

    /// <summary>The body or the commit failed with an expected error; everything was rolled back.</summary>
    Failed = 1,

    /// <summary>The policy needs a session and the caller has none (401).</summary>
    Unauthenticated = 2,

    /// <summary>The caller does not satisfy the policy (403).</summary>
    Forbidden = 3,

    /// <summary>The message or the idempotency key was already processed; the body did not run.</summary>
    Duplicate = 4,

    /// <summary>The body failed with a code the trigger declared as already handled; it counts as success.</summary>
    AlreadyHandled = 5,

    /// <summary>The caller may do it, and has to prove who they are again first (403, with a code of its own).</summary>
    ReauthenticationRequired = 6,
}
