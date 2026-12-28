using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.IntegrationTests.Members;

/// <summary>The authorizer of the tests, watched.</summary>
internal sealed class WatchedAuthorizer(IAuthorizer inner, MembershipWatch watch) : IAuthorizer
{
    public async ValueTask<Membership?> FindMembershipAsync(
        ICurrentPrincipal principal,
        TenantId tenant,
        CancellationToken cancellationToken
    )
    {
        watch.Asked(principal.SubjectId!);
        return watch.Answer(
            principal.SubjectId!,
            await inner.FindMembershipAsync(principal, tenant, cancellationToken)
        );
    }

    public bool IsAllowed(AuthorizationRequest request)
    {
        if (request.Principal.SubjectId is { } person)
            watch.Decided(person, request.Membership);

        return inner.IsAllowed(request);
    }
}
