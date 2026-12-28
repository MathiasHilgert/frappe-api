using System.Net.Http.Headers;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>Writes a translation the way a client does: it reads the widget first, and says which version it saw.</summary>
internal static class TranslationRequests
{
    public static async Task<HttpResponseMessage> WriteTranslationAsync(
        this HttpClient client,
        WidgetId id,
        string language,
        string text
    )
    {
        using var read = await client.GetAsync(new Uri($"widgets/{id.Value}", UriKind.Relative));
        return await client.WriteTranslationAsync(id, language, text, read.Headers.ETag);
    }

    public static async Task<HttpResponseMessage> WriteTranslationAsync(
        this HttpClient client,
        WidgetId id,
        string language,
        string text,
        EntityTagHeaderValue? seen
    )
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Put,
            new Uri($"widgets/{id.Value}/description/translations/{language}", UriKind.Relative)
        )
        {
            Content = JsonContent.Create(new { text }),
        };
        if (seen is not null)
            request.Headers.IfMatch.Add(seen);

        return await client.SendAsync(request);
    }
}
