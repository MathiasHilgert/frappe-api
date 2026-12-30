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
using Microsoft.Net.Http.Headers;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>
/// The endpoint trigger: the filter the route group puts on every endpoint. It resolves the tenant, if any, runs
/// the endpoint inside the pipeline as one unit of work, and only then lets the response out.
/// </summary>
internal static class EndpointTrigger
{
    /// <summary>How long a client waits before it retries a 503, in seconds.</summary>
    private const string RetryAfterSeconds = "10";

    private const char RevisionSeparator = '.';

    public static EndpointFilterDelegate Create(EndpointFilterFactoryContext factory, EndpointFilterDelegate next)
    {
        var plan = EndpointPlan.For(factory.MethodInfo, factory.ApplicationServices);
        return context => RunAsync(plan, context, next);
    }

    /// <summary>
    /// Refuses whoever has to sign in first. It is the pipeline that does, as with any other refusal, so it is counted and
    /// logged like one; nothing of the request is read, and no tenant is looked for.
    /// </summary>
    public static async Task RefuseAsync(EndpointPlan plan, HttpContext http)
    {
        await SettleLanguageAsync(http, tenant: null);
        var outcome = await http
            .RequestServices.GetRequiredService<ITriggerPipeline>()
            .RunAsync<object?>(
                InvocationOf(plan, http, EndpointCaller.InNoTenant(http)),
                (_, _) =>
                    throw new InvalidOperationException($"{plan.Descriptor.Name} ran for somebody with no session."),
                Verdict,
                http.RequestAborted
            );
        await ((IResult)Respond(http, outcome)!).ExecuteAsync(http);
    }

    internal static TriggerSource SourceOf(HttpContext http) =>
        new(
            RequestOrigin.Of(http) is { Length: > 0 } address ? address : null,
            RequestDevice.Of(http.Request.Headers.UserAgent)
        );

    private static async ValueTask<object?> RunAsync(
        EndpointPlan plan,
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next
    )
    {
        var http = context.HttpContext;
        var caller = plan.IsGlobal
            ? EndpointCaller.InNoTenant(http)
            : await EndpointCaller.InTenantOfRouteAsync(plan, http);
        if (caller is null)
            return Problems.Of(StatusCodes.Status404NotFound);

        // Only a caller who may know the tenant is answered in the tenant's language: anyone else would learn that it exists.
        // Whoever has to sign in was refused before.
        await SettleLanguageAsync(http, caller.TenantId);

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

        var (expectedVersion, key, invalid) = await ReadHeadersAsync(http);
        if (invalid is not null)
            return invalid;

        var (principal, refusal) = await EndpointCaller.InFoundTenantAsync(plan, http, caller, key);
        if (refusal is not null)
            return WithRetryAfter(http, refusal);

        if (principal.TenantId != caller.TenantId)
            await SettleLanguageAsync(http, principal.TenantId);

        // Of a global route the module keeps the key: the platform would have to know the tenant before it is born.
        var idempotency = key is null || plan.IsGlobal ? null : Idempotency.ReservationOf(key, principal);

        var invocation = InvocationOf(plan, http, principal) with
        {
            ExpectedVersion = expectedVersion,
            Idempotency = idempotency,
            RequestKey = plan.IsGlobal ? key : null,
        };
        var outcome = await RunInPipelineAsync(plan, context, next, invocation);
        var result = Respond(http, outcome);
        return idempotency is null ? result : await Idempotency.SettleAsync(http, idempotency, outcome, result);
    }

    private static RequestLocale LocaleOf(HttpContext http) => http.Features.Get<RequestLocale>()!;

    private static TriggerInvocation InvocationOf(EndpointPlan plan, HttpContext http, ICurrentPrincipal principal)
    {
        var locale = LocaleOf(http);
        return new()
        {
            Descriptor = plan.Descriptor,
            Principal = principal,
            Source = SourceOf(http),
            Locale = locale.Current,
            Reader = locale.Reader,
            TakenByDefault = locale.TakenByDefault,
        };
    }

    /// <summary>A caller who named no language is answered in the one of the tenant their work is in.</summary>
    private static async ValueTask SettleLanguageAsync(HttpContext http, TenantId? tenant)
    {
        var locale = LocaleOf(http);
        if (locale.Negotiated is not null)
            return;

        var resolver = http.RequestServices.GetRequiredService<LocaleResolver>();
        locale.Settle(await resolver.DefaultsOfAsync(tenant, http.RequestAborted));
    }

    /// <summary>The version the caller expects and the key of their request, or the problem of the first that is wrong.</summary>
    private static async ValueTask<(long? Version, RequestKey? Key, IResult? Invalid)> ReadHeadersAsync(
        HttpContext http
    )
    {
        var (version, invalidVersion) = ReadExpectedVersion(http);
        if (invalidVersion is not null)
            return (null, null, invalidVersion);

        var (key, invalidKey) = await Idempotency.ReadAsync(http);
        return (version, key, invalidKey);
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

    /// <summary>The version the caller expects, when its endpoint takes one, or the problem of a header that is missing or wrong.</summary>
    private static (long? Version, IResult? Invalid) ReadExpectedVersion(HttpContext http)
    {
        if (http.GetEndpoint()?.Metadata.GetMetadata<IfMatchMetadata>() is not { } convention)
            return (null, null);

        var header = http.Request.Headers.IfMatch.ToString();
        if (header.Length == 0)
            return (null, convention.IsRequired ? Problems.Of(StatusCodes.Status428PreconditionRequired) : null);

        if (TryReadVersion(header, out var version))
            return (version, null);

        var invalid = Problems.Invalid(
            ErrorProblems.InvalidIfMatchCode,
            "If-Match must carry the version of what this endpoint changes, such as \"7\".",
            HeaderNames.IfMatch
        );
        return (null, invalid);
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
}
