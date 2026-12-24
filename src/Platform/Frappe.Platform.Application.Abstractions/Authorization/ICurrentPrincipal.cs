using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>Who the current trigger runs as. Handlers inject this, never the HTTP context.</summary>
public interface ICurrentPrincipal
{
    PrincipalKind Kind { get; }

    /// <summary>Who acts, for whoever writes it down. Nothing is authorized with it.</summary>
    Actor Actor { get; }

    /// <summary>The caller's id as the identity module knows it; <see langword="null"/> unless <see cref="Kind"/> is User.</summary>
    /// <remarks>It is a UUID for whoever signed up; only the development stand-in accepts any name.</remarks>
    string? SubjectId { get; }

    /// <summary>The session the caller presented; <see langword="null"/> when nobody signed in to cause this work.</summary>
    string? SessionId { get; }

    /// <summary>
    /// When the person last proved who they are in this session: as they signed in, or again since. It is what a
    /// message marked <see cref="StepUpAttribute"/> asks about.
    /// </summary>
    DateTimeOffset? ProvenAt { get; }

    /// <summary>The tenant of the current trigger; <see langword="null"/> for work that belongs to no tenant.</summary>
    TenantId? TenantId { get; }
}
