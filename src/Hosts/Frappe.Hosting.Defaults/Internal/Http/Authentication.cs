using System.Net.Http.Headers;
using System.Security.Claims;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>
/// The authentication step of every request: the <c>Authorization</c> header selects an authenticator by scheme.
/// No header is an anonymous request; a credential nobody accepts is a 401, even on a public endpoint. That answer
/// waits for the rate limiter, so whoever tries credentials is counted like any caller with no session.
/// </summary>
internal static class Authentication
{
    public const string SubjectClaim = "sub";

    public static async Task RunAsync(HttpContext context, RequestDelegate next)
    {
        // A provider webhook is authenticated by its signature. Whatever it sends as Authorization is the
        // provider's business and is never read as a session.
        var isWebhook = context.GetEndpoint()?.Metadata.GetMetadata<WebhookMetadata>() is not null;
        var header = context.Request.Headers.Authorization.ToString();
        if (header.Length > 0 && !isWebhook)
        {
            var principal = await AuthenticateAsync(context, header);
            if (principal is null)
            {
                context.Features.Set(RejectedCredential.Instance);
                await next(context);
                return;
            }

            context.Features.Set(new RequestSession(principal));

            // The rate limiter partitions by this claim.
            context.User = new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(SubjectClaim, principal.SubjectId ?? string.Empty)], "Frappe")
            );
        }

        await next(context);
    }

    /// <summary>
    /// Answers a credential nobody accepted, before anything runs for it, and whoever came with none where one is needed,
    /// before anything of their request is read: what else is wrong with it is not told to them.
    /// </summary>
    public static async Task RefuseAsync(HttpContext context, RequestDelegate next)
    {
        if (context.Features.Get<RejectedCredential>() is not null)
            await Problems.WriteAsync(context, StatusCodes.Status401Unauthorized);
        else if (
            context.GetEndpoint()?.Metadata.GetMetadata<EndpointPlan>() is { NeedsSession: true } plan
            && !HasSession(context)
        )
            await EndpointTrigger.RefuseAsync(plan, context);
        else
            await next(context);
    }

    private static bool HasSession(HttpContext context) => context.Features.Get<RequestSession>() is not null;

    private static async ValueTask<ICurrentPrincipal?> AuthenticateAsync(HttpContext context, string header)
    {
        if (
            !AuthenticationHeaderValue.TryParse(header, out var parsed) || parsed.Parameter is not { Length: > 0 } value
        )
            return null;

        var authenticator = context
            .RequestServices.GetServices<IAuthenticator>()
            .FirstOrDefault(candidate =>
                string.Equals(candidate.Scheme, parsed.Scheme, StringComparison.OrdinalIgnoreCase)
            );
        if (authenticator is null)
            return null;

        // It runs before the pipeline, so nothing else tries again when the connection it is given was lost.
        var principal = await context
            .RequestServices.GetRequiredService<ITriggerRetryStrategy>()
            .ExecuteAsync(
                (_, token) => authenticator.AuthenticateAsync(new Credential(parsed.Scheme, value), token),
                context.RequestAborted
            );

        // A request never runs as the system principal, whatever an authenticator returns.
        return principal is { Kind: PrincipalKind.User } ? principal : null;
    }
}
