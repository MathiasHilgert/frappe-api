using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Testing;

/// <summary>The session an HTTP test presents, without a real login.</summary>
public sealed record TestSession
{
    public string Subject { get; init; } = "user-1";

    /// <summary>The tenant the session is pinned to, like a terminal bound to its business.</summary>
    public TenantId? Pinned { get; init; }

    /// <summary>The tenants an unpinned session is a member of.</summary>
    public IReadOnlyList<TenantId> Memberships { get; init; } = [];

    public IReadOnlyList<string> Permissions { get; init; } = [];

    /// <summary>Whether the person has just authenticated again.</summary>
    public bool SteppedUp { get; init; }
}
