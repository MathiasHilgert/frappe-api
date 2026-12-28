using System.Net;
using System.Net.Http.Headers;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>
/// Changes the texts of a widget the way a client does: it reads the widget first, says which version it saw, and does it
/// again when a translation arrived in between.
/// </summary>
internal static class TranslationRequests
{
    public static Task<HttpResponseMessage> DescribeAsync(
        this HttpClient client,
        WidgetId id,
        string text,
        string mode,
        string language = "es"
    ) => client.AsSeenAsync(id, seen => client.DescribeAsync(id, text, mode, seen, language));

    public static Task<HttpResponseMessage> DescribeAsync(
        this HttpClient client,
        WidgetId id,
        string text,
        string mode,
        EntityTagHeaderValue? seen,
        string language = "es"
    ) =>
        client.PutAsync(
            $"widgets/{id.Value}/description",
            new
            {
                language,
                text,
                mode,
            },
            seen
        );

    public static Task<HttpResponseMessage> WriteTranslationAsync(
        this HttpClient client,
        WidgetId id,
        string language,
        string text
    ) => client.AsSeenAsync(id, seen => client.WriteTranslationAsync(id, language, text, seen));

    public static Task<HttpResponseMessage> WriteTranslationAsync(
        this HttpClient client,
        WidgetId id,
        string language,
        string text,
        EntityTagHeaderValue? seen
    ) => client.PutAsync($"widgets/{id.Value}/description/translations/{language}", new { text }, seen);

    private static async Task<HttpResponseMessage> AsSeenAsync(
        this HttpClient client,
        WidgetId id,
        Func<EntityTagHeaderValue?, Task<HttpResponseMessage>> change
    )
    {
        while (true)
        {
            using var read = await client.GetAsync(new Uri($"widgets/{id.Value}", UriKind.Relative));
            var response = await change(read.Headers.ETag);
            if (response.StatusCode != HttpStatusCode.PreconditionFailed)
                return response;

            response.Dispose();
        }
    }

    private static async Task<HttpResponseMessage> PutAsync(
        this HttpClient client,
        string route,
        object body,
        EntityTagHeaderValue? seen
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri(route, UriKind.Relative));
        request.Content = JsonContent.Create(body);
        if (seen is not null)
            request.Headers.IfMatch.Add(seen);

        return await client.SendAsync(request);
    }
}
