namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>One policy evaluation: does this principal satisfy the policy of this message at all?</summary>
/// <param name="Principal">The caller.</param>
/// <param name="Policy">The single policy the message declares.</param>
/// <param name="Message">The command or query type.</param>
/// <param name="RequiresStepUp">Whether the message also demands re-authentication.</param>
public sealed record AuthorizationRequest(
    ICurrentPrincipal Principal,
    PolicyAttribute Policy,
    Type Message,
    bool RequiresStepUp
);
