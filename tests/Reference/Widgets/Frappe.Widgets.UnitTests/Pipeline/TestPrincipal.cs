using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Widgets.UnitTests.Pipeline;

internal sealed record TestPrincipal(PrincipalKind Kind, string? SubjectId, TenantId? TenantId) : ICurrentPrincipal
{
    public static readonly TenantId Tenant = new(Guid.Parse("0193b3a0-0000-7000-8000-000000000001"));

    public static TestPrincipal User { get; } = new(PrincipalKind.User, "user-1", Tenant);

    /// <summary>Somebody with an account, which is what something of one's own is found by.</summary>
    public static TestPrincipal Person { get; } =
        new(PrincipalKind.User, "0193b3a0-0000-7000-8000-000000000002", Tenant);

    public static TestPrincipal Anonymous { get; } = new(PrincipalKind.Anonymous, SubjectId: null, Tenant);

    public static TestPrincipal System { get; } = new(PrincipalKind.System, SubjectId: null, Tenant);

    public Actor Actor => Actor.Of(Kind, SubjectId);

    public string? SessionId { get; init; }

    public DateTimeOffset? ProvenAt { get; init; }
}
