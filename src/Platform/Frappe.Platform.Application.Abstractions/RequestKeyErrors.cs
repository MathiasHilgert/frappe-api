using Frappe.Platform.Primitives;

namespace Frappe.Platform.Application.Abstractions;

/// <summary>What a request is answered when another one has its <c>Idempotency-Key</c>, whoever keeps the keys.</summary>
public static class RequestKeyErrors
{
    public const string InProgressCode = "platform.request.idempotency_in_progress";

    public const string ReusedCode = "platform.request.idempotency_key_reused";

    /// <summary>The first request with the key has not ended: sent again a moment later, this one finds its answer.</summary>
    public static readonly Error InProgress = Error.Conflict(
        InProgressCode,
        "A request with this Idempotency-Key is still in progress."
    );

    /// <summary>The key belongs to another request.</summary>
    public static readonly Error Reused = Error.BusinessRule(
        ReusedCode,
        "This Idempotency-Key was already used with a different request."
    );
}
