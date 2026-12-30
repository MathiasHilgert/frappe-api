using System.Security.Cryptography;
using System.Text;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Http;
using Frappe.Platform.Triggers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>
/// The HTTP half of idempotency: which request a key belongs to, what the response looks like when it is stored,
/// and how each outcome is answered. The pipeline reserves the key; the store keeps it.
/// </summary>
internal static class Idempotency
{
    /// <summary>The headers that describe a stored body or point at its result.</summary>
    private static readonly string[] StoredHeaders =
    [
        HeaderNames.ContentType,
        HeaderNames.ContentLanguage,
        HeaderNames.Location,
        HeaderNames.ETag,
        HeaderNames.RetryAfter,
    ];

    /// <summary>The body is read twice, by the framework and by the hash: it is kept from the start.</summary>
    public static Task BufferAsync(HttpContext context, RequestDelegate next)
    {
        if (
            context.GetEndpoint()?.Metadata.GetMetadata<IdempotencyMetadata>() is not null
            && context.Request.Headers.ContainsKey(IdempotencyMetadata.Header)
        )
            context.Request.EnableBuffering();

        return next(context);
    }

    /// <summary>
    /// The key of the request, when its endpoint requires one. A key that is missing, empty or too long is answered
    /// with the problem returned next to it.
    /// </summary>
    public static async ValueTask<(RequestKey? Key, IResult? Invalid)> ReadAsync(HttpContext http)
    {
        if (http.GetEndpoint()?.Metadata.GetMetadata<IdempotencyMetadata>() is null)
            return (null, null);

        var key = http.Request.Headers[IdempotencyMetadata.Header].ToString();
        if (key.Length is 0 or > IdempotencyMetadata.MaxKeyLength)
        {
            var invalid = Problems.Invalid(
                ErrorProblems.InvalidIdempotencyKeyCode,
                $"{IdempotencyMetadata.Header} is required and must have between 1 and {IdempotencyMetadata.MaxKeyLength} characters.",
                IdempotencyMetadata.Header
            );
            return (null, invalid);
        }

        return (new RequestKey(key, await HashAsync(http.Request)), null);
    }

    /// <summary>What the platform reserves for a request that has a key: one arrival of it, in its tenant.</summary>
    public static IdempotencyRequest ReservationOf(RequestKey key, ICurrentPrincipal principal) =>
        new(
            principal.TenantId!.Value,
            principal.SubjectId ?? string.Empty,
            key.Value,
            key.RequestHash,
            Guid.CreateVersion7()
        );

    public static ProblemHttpResult InProgress() => TypedResults.Problem(RequestKeyErrors.InProgress.ToProblem());

    /// <summary>Runs the result into memory: the response exists before the commit and nothing has been sent.</summary>
    public static async Task<IdempotentResponse> CaptureAsync(HttpContext http, object? result)
    {
        var response = http.Response;
        var wire = response.Body;
        using var buffer = new MemoryStream();
        response.Body = buffer;
        try
        {
            if (result is IResult known)
                await known.ExecuteAsync(http);
            else if (result is not null)
                await response.WriteAsJsonAsync(result, result.GetType(), http.RequestAborted);

            await response.BodyWriter.FlushAsync(http.RequestAborted);

            // Whoever sends it again may read in another language, and is answered with what was said the first time.
            if (response.Headers.ContentLanguage.Count == 0 && http.Features.Get<RequestLocale>() is { } locale)
                response.Headers.ContentLanguage = locale.Current.Value;

            Dictionary<string, string> headers = new(StringComparer.OrdinalIgnoreCase);
            foreach (var name in StoredHeaders)
            {
                if (response.Headers.TryGetValue(name, out var value))
                    headers[name] = value.ToString();
            }

            return new IdempotentResponse(response.StatusCode, headers, buffer.ToArray());
        }
        finally
        {
            // What was captured is written again from the capture; nothing of it stays on the live response.
            response.Body = wire;
            response.StatusCode = StatusCodes.Status200OK;
            response.Headers.ContentLength = null;
            foreach (var name in StoredHeaders)
                response.Headers.Remove(name);
        }
    }

    /// <summary>Answers a run that used a key, and records or releases the key when the run failed.</summary>
    public static async ValueTask<object?> SettleAsync(
        HttpContext http,
        IdempotencyRequest request,
        TriggerOutcome<object?> outcome,
        object? result
    )
    {
        if (outcome is { Status: TriggerStatus.Duplicate, Idempotency: { } reservation })
        {
            return reservation switch
            {
                { State: IdempotencyState.Completed, Response: { } stored } => new StoredResult(stored, isReplay: true),
                { State: IdempotencyState.Mismatch } => TypedResults.Problem(RequestKeyErrors.Reused.ToProblem()),
                _ => InProgress(),
            };
        }

        if (outcome is { Status: TriggerStatus.Succeeded, Value: Captured committed })
            return new StoredResult(committed.Response, isReplay: false);

        // The run was rolled back. A 4xx says something about the request, so a retry gets the same answer; a
        // 5xx says nothing about it, so the key is given back and a retry runs. So does being sent to prove who they
        // are, or to wait: once done, the same request is meant to go through.
        var store = http.RequestServices.GetRequiredService<IIdempotencyStore>();
        var response = await CaptureAsync(http, result);
        if (
            response.StatusCode >= StatusCodes.Status500InternalServerError
            || outcome.Status == TriggerStatus.ReauthenticationRequired
            || result is ProblemHttpResult { ProblemDetails: WaitProblem }
        )
            await store.ReleaseAsync(request, CancellationToken.None);
        else
            await store.CompleteSeparatelyAsync(request, response, CancellationToken.None);

        return new StoredResult(response, isReplay: false);
    }

    /// <summary>The same key with another method, path, query or body is another request.</summary>
    private static async ValueTask<string> HashAsync(HttpRequest request)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes($"{request.Method}\n{request.Path}{request.QueryString}\n"));

        request.Body.Position = 0;
        var buffer = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, request.HttpContext.RequestAborted)) > 0)
            hash.AppendData(buffer, 0, read);

        request.Body.Position = 0;
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
