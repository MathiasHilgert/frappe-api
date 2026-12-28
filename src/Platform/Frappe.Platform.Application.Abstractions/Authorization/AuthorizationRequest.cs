namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>One policy evaluation: does this principal satisfy the policy of this message at all?</summary>
/// <param name="Principal">The caller.</param>
/// <param name="Policy">The single policy the message declares.</param>
/// <param name="Message">The command or query type.</param>
public sealed record AuthorizationRequest(ICurrentPrincipal Principal, PolicyAttribute Policy, Type Message)
{
    /// <summary>What the caller is in the tenant of the work; <see langword="null"/> outside of one, or for no member.</summary>
    public Membership? Membership => (Principal as TenantScopedPrincipal)?.Membership;
}
