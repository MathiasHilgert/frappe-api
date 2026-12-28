using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SessionPrincipal = Frappe.Hosting.Defaults.Internal.Identity.SessionPrincipal;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>
/// Who a request acts as and in which tenant: the one its route names, the one the server finds for it, or none.
/// </summary>
internal static partial class EndpointCaller
{
    /// <summary>The caller of a global route, who acts in no tenant even when the session is pinned to one.</summary>
    public static ICurrentPrincipal InNoTenant(HttpContext http)
    {
        var session = SessionOf(http);
        return new SessionPrincipal(session.Kind, session.SubjectId, TenantId: null)
        {
            Actor = session.Actor,
            SessionId = session.SessionId,
            ProvenAt = session.ProvenAt,
        };
    }

    /// <summary>
    /// The caller acting in the tenant the module finds for the request, when its endpoint works in one, or the answer that
    /// refuses it. It is asked once, so a run that is tried again stays where it was. Whoever has no account is asked nothing
    /// and goes on in no tenant: the pipeline refuses them.
    /// </summary>
    public static async ValueTask<(ICurrentPrincipal Caller, IResult? Refusal)> InFoundTenantAsync(
        EndpointPlan plan,
        HttpContext http,
        ICurrentPrincipal caller,
        RequestKey? key
    )
    {
        if (
            http.GetEndpoint()?.Metadata.GetMetadata<FoundTenantMetadata>() is not { } finder
            || caller.Kind != PrincipalKind.User
            || !Guid.TryParse(caller.SubjectId, out var account)
        )
        {
            return (caller, null);
        }

        var found = await FindAsync(http, finder, new(account, key?.Value, http.Request.RouteValues));
        if (found.IsFailure)
            return (caller, TypedResults.Problem(found.Error.ToProblem()));

        // What a query of no rows leaves when nobody looked. Tables of no tenant would take it as one more.
        if (found.Value == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"{finder.Port.Name} found a tenant with no id: when there is none it answers an error."
            );
        }

        var tenant = new TenantId(found.Value);
        var session = SessionOf(http);
        if (session.TenantId is null || session.TenantId == tenant)
            return (new TenantScopedPrincipal(caller, tenant), null);

        await RecordStrangerAsync(plan, http, session, tenant);
        return (caller, Problems.Of(StatusCodes.Status404NotFound));
    }

    /// <summary>The caller acting in the tenant of the URL, or nothing when the caller may not know that tenant.</summary>
    public static async ValueTask<ICurrentPrincipal?> InTenantOfRouteAsync(EndpointPlan plan, HttpContext http)
    {
        if (http.RequestServices.GetRequiredService<ITenantResolver>().Resolve(http) is not { } id)
            return null;

        var tenant = new TenantId(id);
        var session = SessionOf(http);
        if (session.TenantId is null || session.TenantId == tenant)
        {
            // An anonymous caller reaches only public endpoints, which belong to no member in particular.
            if (session.Kind != PrincipalKind.User)
                return new TenantScopedPrincipal(session, tenant);

            var (wasAnswered, membership) = await FindMembershipAsync(http, session, tenant);
            if (membership is not null)
                return new TenantScopedPrincipal(session, tenant) { Membership = membership };

            // Nobody could say whether they are: that is an outage of ours, and they tried nothing.
            if (!wasAnswered)
                return null;
        }

        await RecordStrangerAsync(plan, http, session, tenant);
        return null;
    }

    private static ICurrentPrincipal SessionOf(HttpContext http) =>
        http.Features.Get<RequestSession>()?.Principal ?? SessionPrincipal.Anonymous;

    /// <summary>
    /// Asks the module in a short read of no tenant, closed before the unit of work of the run opens: a request holds one
    /// connection at a time. It runs before the pipeline, so nothing else tries again when that connection is lost.
    /// </summary>
    private static ValueTask<Result<Guid>> FindAsync(HttpContext http, FoundTenantMetadata finder, TenantClue clue) =>
        http
            .RequestServices.GetRequiredService<ITriggerRetryStrategy>()
            .ExecuteAsync(
                async (_, token) =>
                {
                    var scope = http.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
                    await using (scope)
                    {
                        var session = await http
                            .RequestServices.GetRequiredService<IUnitOfWorkFactory>()
                            .BeginAsync(scope.ServiceProvider, new(Tenant: null, ReadOnly: true), token);
                        await using (session)
                            return await finder.FindAsync(
                                scope.ServiceProvider.GetRequiredService(finder.Port),
                                clue,
                                token
                            );
                    }
                },
                http.RequestAborted
            );

    /// <summary>
    /// Somebody named a tenant they are no member of. They are answered as if it did not exist, whether or not it does, and
    /// the audit of that tenant says nothing: this one is for whoever runs the platform.
    /// </summary>
    private static async Task RecordStrangerAsync(
        EndpointPlan plan,
        HttpContext http,
        ICurrentPrincipal session,
        TenantId tenant
    ) =>
        await http
            .RequestServices.GetRequiredService<IAuditRecorder>()
            .RecordAsync(
                new()
                {
                    Kind = AuditNoticeKind.Denied,
                    Descriptor = plan.Descriptor,
                    OperationId = Guid.CreateVersion7(
                        http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow()
                    ),
                    TenantId = null,
                    Actor = session.Actor,
                    SessionId = session.SessionId,
                    Source = EndpointTrigger.SourceOf(http),
                    NamedTenant = tenant,
                },
                CancellationToken.None
            );

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Authorization fails closed on any error; the exception is logged."
    )]
    private static async ValueTask<(bool WasAnswered, Membership? Membership)> FindMembershipAsync(
        HttpContext http,
        ICurrentPrincipal session,
        TenantId tenant
    )
    {
        var authorizer = http.RequestServices.GetRequiredService<IAuthorizer>();
        try
        {
            // It runs before the pipeline, so nothing else tries again when the connection is lost.
            var membership = await http
                .RequestServices.GetRequiredService<ITriggerRetryStrategy>()
                .ExecuteAsync(
                    (_, token) => authorizer.FindMembershipAsync(session, tenant, token),
                    http.RequestAborted
                );
            return (true, membership);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.MembershipFailed(
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(EndpointCaller)),
                exception
            );
            return (false, null);
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The membership check failed; the request is answered as not found."
        )]
        public static partial void MembershipFailed(ILogger logger, Exception exception);
    }
}
