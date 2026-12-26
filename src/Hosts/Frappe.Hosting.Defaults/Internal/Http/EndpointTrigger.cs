using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Http;
using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using SessionPrincipal = Frappe.Hosting.Defaults.Internal.Identity.SessionPrincipal;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>
/// The endpoint trigger: the filter the route group puts on every endpoint. It resolves the tenant, if any, runs
/// the endpoint inside the pipeline as one unit of work, and only then lets the response out.
/// </summary>
internal static partial class EndpointTrigger
{
    /// <summary>How long a client waits before it retries a 503, in seconds.</summary>
    private const string RetryAfterSeconds = "10";

    private const char RevisionSeparator = '.';

    public static EndpointFilterDelegate Create(EndpointFilterFactoryContext factory, EndpointFilterDelegate next)
    {
        var plan = EndpointPlan.For(factory.MethodInfo, factory.ApplicationServices);
        return context => RunAsync(plan, context, next);
    }

    private static async ValueTask<object?> RunAsync(
        EndpointPlan plan,
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next
    )
    {
        var http = context.HttpContext;
        var services = http.RequestServices;
        if ((plan.IsGlobal ? WithoutTenant(http) : await PrincipalAsync(plan, http)) is not { } principal)
            return Problems.Of(StatusCodes.Status404NotFound);

        // Only a caller who may know the tenant is answered in the tenant's language.
        var locale = http.Features.Get<RequestLocale>()!;
        if (locale.Negotiated is null)
        {
            var resolver = services.GetRequiredService<LocaleResolver>();
            locale.Settle(await resolver.DefaultOfAsync(principal.TenantId, http.RequestAborted));
        }

        // The framework could not read the route or the query: it set 400 and will not call the endpoint.
        // Nothing runs, so nothing is reserved, authorized or stored. A body it cannot read never gets here:
        // that 400 is written by the problem details service, with the same code.
        if (http.Response.StatusCode == StatusCodes.Status400BadRequest)
        {
            return Problems.Invalid(
                ErrorProblems.CodeOf(StatusCodes.Status400BadRequest),
                ErrorProblems.DetailOf(StatusCodes.Status400BadRequest)
            );
        }

        long? expectedVersion = null;
        if (http.GetEndpoint()?.Metadata.GetMetadata<IfMatchMetadata>() is not null)
        {
            var header = http.Request.Headers.IfMatch.ToString();
            if (header.Length > 0 && !TryReadVersion(header, out expectedVersion))
            {
                return Problems.Invalid(
                    ErrorProblems.InvalidIfMatchCode,
                    "If-Match must carry the ETag of the resource, such as \"7\".",
                    HeaderNames.IfMatch
                );
            }
        }

        var (idempotency, invalidKey) = await Idempotency.ReadAsync(http, principal);
        if (invalidKey is not null)
            return invalidKey;

        var invocation = new TriggerInvocation
        {
            Descriptor = plan.Descriptor,
            Principal = principal,
            Source = SourceOf(http),
            ExpectedVersion = expectedVersion,
            Idempotency = idempotency,
            Locale = locale.Current,
            Reader = locale.Reader,
        };
        var outcome = await RunInPipelineAsync(plan, context, next, invocation);
        var result = Respond(http, outcome);
        return idempotency is null ? result : await Idempotency.SettleAsync(http, idempotency, outcome, result);
    }

    private static async ValueTask<TriggerOutcome<object?>> RunInPipelineAsync(
        EndpointPlan plan,
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next,
        TriggerInvocation invocation
    )
    {
        var http = context.HttpContext;
        var idempotency = invocation.Idempotency;
        try
        {
            return await http
                .RequestServices.GetRequiredService<ITriggerPipeline>()
                .RunAsync(
                    invocation,
                    async (scope, token) =>
                    {
                        // The framework bound these from the request's scope before any filter ran. The unit
                        // of work lives in the scope of the attempt, so the endpoint gets its services there.
                        foreach (var argument in plan.ServiceArguments)
                            context.Arguments[argument.Index] = scope.Services.GetRequiredService(argument.Type);

                        var value = await next(context);
                        if (idempotency is null || !Verdict(value).IsSuccess)
                            return value;

                        // The response is built now, before the commit, and stored in the same unit of work:
                        // the effects and the answer a retry will get commit together or not at all.
                        var result = Unwrap(value);
                        SetETag(http, result);
                        var response = await Idempotency.CaptureAsync(http, result);
                        var store = scope.Services.GetRequiredService<IIdempotencyStore>();
                        if (!await store.CompleteAsync(idempotency, response, token))
                        {
                            // The lease expired and another arrival of the request took the key: that one
                            // answers. This one rolls back, like any duplicate of a request in progress.
                            return Idempotency.InProgress();
                        }

                        return new Captured(value, response);
                    },
                    Verdict,
                    http.RequestAborted
                );
        }
        catch when (idempotency is not null)
        {
            // An exception says nothing about the request: the key is given back so a retry runs.
            await http
                .RequestServices.GetRequiredService<IIdempotencyStore>()
                .ReleaseAsync(idempotency, CancellationToken.None);
            throw;
        }
    }

    /// <summary>The caller of a global route, who acts in no tenant even when the session is pinned to one.</summary>
    private static SessionPrincipal WithoutTenant(HttpContext http)
    {
        var session = http.Features.Get<RequestSession>()?.Principal ?? SessionPrincipal.Anonymous;
        return new SessionPrincipal(session.Kind, session.SubjectId, TenantId: null)
        {
            Actor = session.Actor,
            SessionId = session.SessionId,
            ProvenAt = session.ProvenAt,
        };
    }

    /// <summary>The caller acting in the tenant of the URL, or nothing when the caller may not know that tenant.</summary>
    private static async ValueTask<ICurrentPrincipal?> PrincipalAsync(EndpointPlan plan, HttpContext http)
    {
        var services = http.RequestServices;
        if (services.GetRequiredService<ITenantResolver>().Resolve(http) is not { } id)
            return null;

        var tenant = new TenantId(id);
        var session = http.Features.Get<RequestSession>()?.Principal ?? SessionPrincipal.Anonymous;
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
                    Source = SourceOf(http),
                    NamedTenant = tenant,
                },
                CancellationToken.None
            );

    private static TriggerSource SourceOf(HttpContext http) =>
        new(
            RequestOrigin.Of(http) is { Length: > 0 } address ? address : null,
            RequestDevice.Of(http.Request.Headers.UserAgent)
        );

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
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
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(EndpointTrigger)),
                exception
            );
            return null;
        }
    }

    private static bool TryReadVersion(string header, out long? version)
    {
        version = null;
        var value = header.Trim();
        if (value.Length < 3 || value[0] != '"' || value[^1] != '"')
            return false;

        // What follows the version, if anything, is the revision of the rest of the response: nobody changes it here.
        var tag = value.AsSpan(1, value.Length - 2);
        var end = tag.IndexOf(RevisionSeparator);

        if (!long.TryParse(end < 0 ? tag : tag[..end], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
            return false;

        version = parsed;
        return true;
    }

    /// <summary>The unit of work commits when the endpoint answers with a success status.</summary>
    private static TriggerVerdict Verdict(object? value)
    {
        var result = Unwrap(value);
        var status = (result as IStatusCodeHttpResult)?.StatusCode ?? StatusCodes.Status200OK;
        if (status < StatusCodes.Status400BadRequest)
            return new(IsSuccess: true, ErrorCode: null);

        var code =
            (result as IValueHttpResult)?.Value is ProblemDetails problem
            && problem.Extensions.TryGetValue(ErrorProblems.CodeMember, out var found)
                ? found as string
                : null;
        return new(
            IsSuccess: false,
            code ?? ErrorProblems.CodeOf(status),
            IsFault: status >= StatusCodes.Status500InternalServerError,
            IsMalformed: status == StatusCodes.Status400BadRequest,
            IsRefused: status == StatusCodes.Status403Forbidden
        );
    }

    private static object? Unwrap(object? value) =>
        value switch
        {
            Captured captured => Unwrap(captured.Original),
            INestedHttpResult nested => nested.Result,
            _ => value,
        };

    private static void SetETag(HttpContext http, object? result)
    {
        if ((result as IValueHttpResult)?.Value is not IVersioned versioned)
            return;

        var version = versioned.Version.ToString(CultureInfo.InvariantCulture);
        http.Response.Headers.ETag = versioned is IRevised revised
            ? $"\"{version}{RevisionSeparator}{HashOf(revised.Revision)}\""
            : $"\"{version}\"";
    }

    /// <summary>Short, and of characters a header may carry, whatever the revision says.</summary>
    private static string HashOf(string revision) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(revision)).AsSpan(0, 8));

    private static object? Respond(HttpContext http, TriggerOutcome<object?> outcome)
    {
        switch (outcome.Status)
        {
            case TriggerStatus.Unauthenticated:
                return Problems.Of(StatusCodes.Status401Unauthorized);
            case TriggerStatus.Forbidden:
                return Problems.Of(StatusCodes.Status403Forbidden);
            case TriggerStatus.ReauthenticationRequired:
                return Problems.Of(
                    StatusCodes.Status403Forbidden,
                    ErrorProblems.ReauthenticationRequiredCode,
                    "The person has to prove who they are again before this. Then send the request again."
                );
            default:
                break;
        }

        if (outcome.Error is { } error)
        {
            // The platform's own failure: a dependency that is down, a constraint at commit, a stale version.
            if (string.Equals(error.Code, PlatformErrors.VersionMismatchCode, StringComparison.Ordinal))
            {
                return Problems.Of(
                    StatusCodes.Status412PreconditionFailed,
                    ErrorProblems.PreconditionFailedCode,
                    error.Message
                );
            }

            return WithRetryAfter(http, TypedResults.Problem(error.ToProblem()));
        }

        // An idempotent run already built its response, ETag included.
        if (outcome.Value is Captured captured)
            return captured;

        var result = Unwrap(outcome.Value);
        SetETag(http, result);
        return result is IResult known ? WithRetryAfter(http, known) : result;
    }

    private static IResult WithRetryAfter(HttpContext http, IResult result)
    {
        if (result is IStatusCodeHttpResult { StatusCode: StatusCodes.Status503ServiceUnavailable })
            http.Response.Headers.RetryAfter = RetryAfterSeconds;
        else if (result is ProblemHttpResult { ProblemDetails: WaitProblem problem })
        {
            // Rounded up: whoever waits what it says is never too soon again.
            var seconds = Math.Max(1, (int)Math.Ceiling(problem.RetryAfter.TotalSeconds));
            http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        }

        return result;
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
