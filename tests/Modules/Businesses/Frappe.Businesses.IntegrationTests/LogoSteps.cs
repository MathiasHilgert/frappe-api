using System.Text.Json;
using Frappe.Platform.Http;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.IntegrationTests;

/// <summary>What an owner does with the logo.</summary>
internal static class LogoSteps
{
    /// <summary>Uploads a file as an owner does, and gives the id of the picture.</summary>
    public static async Task<Guid> UploadAsync(this HttpClient client, Guid business, string file = "a corner")
    {
        var picture = await PictureUploads.RequestPictureAsync(file, async body =>
        {
            using HttpRequestMessage request = new(
                HttpMethod.Post,
                BusinessSteps.At($"v1/businesses/{business}/pictures")
            );
            request.Headers.Add(IdempotencyMetadata.Header, Guid.CreateVersion7().ToString("D"));
            request.Content = JsonContent.Create(body, body.GetType());
            return await client.SendAsync(request);
        });
        using var kept = await PictureUploads.SendAsync(picture, file);
        kept.EnsureSuccessStatusCode();
        return picture.GetProperty("id").GetGuid();
    }

    public static async Task ChooseAsync(this HttpClient client, Guid business, Guid? picture)
    {
        using var edited = await client.EditAsync(
            business,
            new { logo = picture is { } id ? new { pictureId = id } : null }
        );
        edited.EnsureSuccessStatusCode();
    }

    /// <summary>What the profile says of the logo.</summary>
    public static async Task<JsonElement> LogoAsync(this HttpClient client, Guid business) =>
        (await client.JsonAsync($"v1/businesses/{business}")).GetProperty("profile").GetProperty("logo");

    /// <summary>What the profile says of the logo, once it is where it is waited for.</summary>
    public static async Task<JsonElement> LogoAsync(this HttpClient client, Guid business, string state)
    {
        JsonElement logo = default;
        await FrappeApp.WaitUntilAsync(
            async () =>
            {
                logo = await client.LogoAsync(business);
                return logo.GetProperty("state").ValueEquals(state);
            },
            $"the logo is {state}",
            TimeSpan.FromSeconds(30)
        );
        return logo;
    }

    /// <summary>A logo that is seen.</summary>
    public static async Task<JsonElement> LogoAsync(
        this BusinessesApp app,
        HttpClient client,
        Guid business,
        string file = "a corner"
    )
    {
        ArgumentNullException.ThrowIfNull(app);
        await client.ChooseAsync(business, await client.UploadAsync(business, file));
        return await client.LogoAsync(business, "ready");
    }
}
