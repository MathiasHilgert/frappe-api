using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Testing;

/// <summary>Uploads a picture as a browser does, to an app that has Media: it asks the Api, and sends the file to the store.</summary>
public static class PictureUploads
{
    public const string Permission = "media.picture.upload";

    /// <summary>Asks where to upload a file of that type and size.</summary>
    public static async Task<HttpResponseMessage> AskForUploadAsync(
        this FrappeApp app,
        TenantId tenant,
        object body,
        string? key = null
    )
    {
        ArgumentNullException.ThrowIfNull(app);
        using var client = app.HttpFor(tenant, Permission);
        using HttpRequestMessage request = new(HttpMethod.Post, "pictures");
        request.Content = JsonContent.Create(body);
        request.Headers.Add("Idempotency-Key", key ?? $"{Guid.NewGuid()}");
        return await client.SendAsync(request);
    }

    /// <summary>A picture that somebody asked for and did not upload.</summary>
    public static Task<JsonElement> RequestPictureAsync(this FrappeApp app, TenantId tenant, string file) =>
        RequestPictureAsync(file, body => app.AskForUploadAsync(tenant, body));

    /// <summary>
    /// The same, asked by whoever the test wants. A machine that is busy finds the store out of reach for a moment, and it is
    /// asked again as a client does.
    /// </summary>
    public static async Task<JsonElement> RequestPictureAsync(string file, Func<object, Task<HttpResponseMessage>> ask)
    {
        ArgumentNullException.ThrowIfNull(ask);
        JsonElement? picture = null;
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                using var response = await ask(
                    new { contentType = "image/png", length = Encoding.UTF8.GetByteCount(file) }
                );
                if (response.StatusCode is HttpStatusCode.ServiceUnavailable)
                    return false;

                if (response.StatusCode is not HttpStatusCode.Created)
                    throw new InvalidOperationException($"Asking for an upload got a {response.StatusCode}.");

                picture = await response.Content.ReadFromJsonAsync<JsonElement>();
                return true;
            },
            "the store is within reach",
            TimeSpan.FromSeconds(30)
        );
        return picture!.Value;
    }

    /// <summary>A picture whose file is uploaded.</summary>
    public static async Task<Guid> UploadPictureAsync(
        this FrappeApp app,
        TenantId tenant,
        string file = "a cup of coffee"
    )
    {
        var picture = await app.RequestPictureAsync(tenant, file);
        using var kept = await SendAsync(picture, file);
        kept.EnsureSuccessStatusCode();
        return picture.GetProperty("id").GetGuid();
    }

    /// <summary>Sends the file to the address and with the headers it was given.</summary>
    public static async Task<HttpResponseMessage> SendAsync(
        JsonElement picture,
        string file,
        string? contentType = null
    )
    {
        using HttpRequestMessage upload = new(HttpMethod.Put, picture.GetProperty("uploadUrl").GetString());
        upload.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(file));
        foreach (var header in picture.GetProperty("uploadHeaders").EnumerateObject())
        {
            var value = header.Value.GetString()!;
            if (header.NameEquals("Content-Type"))
                upload.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType ?? value);
            else if (!header.NameEquals("Content-Length"))
                upload.Headers.TryAddWithoutValidation(header.Name, value);
        }

        return await Outside.SendAsync(upload);
    }
}
