using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>Who the current trigger runs as. Handlers inject this, never the HTTP context.</summary>
public interface ICurrentPrincipal
{
    PrincipalKind Kind { get; }

    /// <summary>The caller's id as the identity module knows it; <see langword="null"/> unless <see cref="Kind"/> is User.</summary>
    string? SubjectId { get; }

    /// <summary>The tenant of the current trigger; <see langword="null"/> for work that belongs to no tenant.</summary>
    TenantId? TenantId { get; }
}
