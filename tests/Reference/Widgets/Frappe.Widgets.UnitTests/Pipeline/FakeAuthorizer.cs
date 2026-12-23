using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>Grants the permissions a test lists, like a role would.</summary>
internal sealed class FakeAuthorizer : IAuthorizer
{
    /// <summary>What a public message asks for here.</summary>
    public const string Everybody = "everybody";

    public HashSet<string> Granted { get; } = new(StringComparer.Ordinal);

    public bool Throws { get; set; }

    public ValueTask<bool> IsAllowedAsync(AuthorizationRequest request, CancellationToken cancellationToken)
    {
        if (Throws)
            throw new InvalidOperationException("The permission store is down.");

        return ValueTask.FromResult(
            (request.Policy is PermissionAttribute permission && Granted.Contains(permission.Name))
                || (request.Policy is PublicAttribute && Granted.Contains(Everybody))
        );
    }

    public ValueTask<bool> IsMemberAsync(
        ICurrentPrincipal principal,
        TenantId tenant,
        CancellationToken cancellationToken
    ) => ValueTask.FromResult(true);
}
