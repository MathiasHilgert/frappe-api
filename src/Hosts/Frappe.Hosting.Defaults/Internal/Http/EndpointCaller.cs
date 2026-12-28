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

        var tenant = new TenantId(found.Value);
        return SessionOf(http).TenantId is { } pinned && pinned != tenant
            ? (caller, Problems.Of(StatusCodes.Status404NotFound))
            : (new TenantScopedPrincipal(caller, tenant), null);
    }

    /// <summary>The caller acting in the tenant of the URL, or nothing when the caller may not know that tenant.</summary>
    public static async ValueTask<ICurrentPrincipal?> InTenantOfRouteAsync(EndpointPlan plan, HttpContext http)
    {
        if (http.RequestServices.GetRequiredService<ITenantResolver>().Resolve(http) is not { } id)
            return null;

        var tenant = new TenantId(id);
        var session = SessionOf(http);
        // An anonymous caller reaches only public endpoints, which belong to no member in particular.
        var isMember = session switch
        {
            { TenantId: { } pinned } => pinned == tenant,
            { Kind: not PrincipalKind.User } => true,
            _ => await IsMemberAsync(http, session, tenant),
        };
        if (isMember is true)
            return new TenantScopedPrincipal(session, tenant);

        // Nobody could say whether they are: that is an outage of ours, and they tried nothing.
        if (isMember is false)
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
    private static async ValueTask<bool?> IsMemberAsync(HttpContext http, ICurrentPrincipal session, TenantId tenant)
    {
        try
        {
            return await http
                .RequestServices.GetRequiredService<IAuthorizer>()
                .IsMemberAsync(session, tenant, http.RequestAborted);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.MembershipFailed(
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(EndpointCaller)),
                exception
            );
            return null;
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
