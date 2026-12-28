using System.Net.Http.Headers;
using Amazon.S3;
using Frappe.Media.Application;
using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Media.Infrastructure.Store;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Media.Infrastructure.Worker;

/// <summary>
/// Asks the Worker of Cloudflare. It gets an address signed for each file it reads or writes, for a few minutes, and no key
/// of the store. Those addresses open files of a business, so what is asked is never logged.
/// </summary>
internal sealed partial class WorkerPicturePreparer(
    HttpClient client,
    StoreClients clients,
    PictureKeys keys,
    MediaSettings settings,
    IOptions<WorkerOptions> worker,
    IOptions<StoreOptions> store,
    TimeProvider time,
    ILogger<WorkerPicturePreparer> logger
) : IPicturePreparer
{
    /// <summary>The longest a call waits, and some more for a clock that goes behind.</summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public async Task<Preparation?> PrepareAsync(
        PictureId picture,
        bool wantsInline,
        CancellationToken cancellationToken
    )
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(worker.Value.Timeout);
        try
        {
            using HttpRequestMessage message = new(HttpMethod.Post, new Uri("./", UriKind.Relative));
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", worker.Value.Secret);
            message.Content = JsonContent.Create(await OrderAsync(picture, wantsInline));
            using var response = await client.SendAsync(message, limited.Token);
            if (response.IsSuccessStatusCode)
            {
                var answer = await response.Content.ReadFromJsonAsync<WorkerAnswer>(limited.Token);
                return Read(picture, answer, wantsInline);
            }

            Log.Busy(logger, picture.Value, (int)response.StatusCode);
            return null;
        }
#pragma warning disable CA1031 // Whatever stops the call (the network, the time, an open circuit, a body that is not JSON) is the Worker being out of reach.
        catch (Exception failure) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            Log.OutOfReach(logger, picture.Value, KindOf(failure));
            return null;
        }
    }

    private static string KindOf(Exception failure) =>
        failure switch
        {
            OperationCanceledException => "Timeout",
            HttpRequestException request => request.HttpRequestError.ToString(),
            _ => failure.GetType().Name,
        };

    private static RefusalReason? ReasonOf(string? told) =>
        told switch
        {
            "missing" => RefusalReason.Missing,
            "not_a_picture" => RefusalReason.NotAPicture,
            "unreadable" => RefusalReason.Unreadable,
            "too_big" => RefusalReason.TooBig,
            _ => null,
        };

    private Preparation? Read(PictureId picture, WorkerAnswer? answer, bool wantsInline)
    {
        if (answer is { Status: "ready" } && (!wantsInline || answer.Inline is { Length: > 0 }))
            return Preparation.Ready(wantsInline ? answer.Inline : null);

        if (answer is { Status: "refused" } && ReasonOf(answer.Reason) is { } reason)
            return Preparation.Refuse(reason);

        Log.NotUnderstood(logger, picture.Value);
        return null;
    }

    private async Task<WorkerOrder> OrderAsync(PictureId picture, bool wantsInline) =>
        new(
            await SignAsync(keys.Original(picture), HttpVerb.GET),
            settings.MostBytes,
            [await OutputAsync(picture, PictureKeys.Large), await OutputAsync(picture, PictureKeys.Small)],
            wantsInline ? new(PictureKeys.Small) : null
        );

    private async Task<WorkerOrder.Output> OutputAsync(PictureId picture, int width) =>
        new(await SignAsync(keys.Copy(picture, width), HttpVerb.PUT), width);

    private async Task<Uri> SignAsync(string key, HttpVerb verb)
    {
        var request = Signed.Request(clients.ForWorker, store.Value.PrivateBucket, verb, time.GetUtcNow() + Lifetime);
        request.Key = key;
        if (verb == HttpVerb.PUT)
            request.ContentType = "image/webp";

        return new(await clients.ForWorker.GetPreSignedURLAsync(request));
    }

    private static partial class Log
    {
        [LoggerMessage(LogLevel.Warning, "Picture {PictureId} was not prepared: the Worker did not answer ({Kind})")]
        public static partial void OutOfReach(ILogger logger, Guid pictureId, string kind);

        [LoggerMessage(LogLevel.Warning, "Picture {PictureId} was not prepared: the Worker answered {Status}")]
        public static partial void Busy(ILogger logger, Guid pictureId, int status);

        [LoggerMessage(
            LogLevel.Error,
            "Picture {PictureId} was not prepared: the Worker answered something this version does not know"
        )]
        public static partial void NotUnderstood(ILogger logger, Guid pictureId);
    }
}
