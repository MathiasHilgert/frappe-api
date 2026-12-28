using System.Text.Json;
using Frappe.Platform.Http;
using Frappe.Platform.Testing;

namespace Frappe.Businesses.IntegrationTests;

/// <summary>What people do with their businesses, over HTTP.</summary>
internal static class BusinessSteps
{
    public static Uri At(string path) => new(path, UriKind.Relative);

    /// <summary>Somebody who is signed in.</summary>
    public static HttpClient Person(this BusinessesApp app, Guid person) =>
        app.Http(new TestSession { Subject = person.ToString("D") });

    public static object Named(string name, string mainType = "restaurant") => new { name, mainType };

    public static async Task<HttpResponseMessage> CreateAsync(this HttpClient client, object body, Guid? key = null)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, At("v1/businesses"));
        request.Headers.Add(IdempotencyMetadata.Header, (key ?? Guid.CreateVersion7()).ToString("D"));
        request.Content = JsonContent.Create(body, body.GetType());
        return await client.SendAsync(request);
    }

    /// <summary>A business of that person, open and new.</summary>
    public static async Task<Guid> NewBusinessAsync(
        this BusinessesApp app,
        Guid person,
        string name = "La Esquina",
        string? language = null
    )
    {
        using var client = app.Person(person);
        using var response = await client.CreateAsync(
            new
            {
                name,
                mainType = "restaurant",
                language,
            }
        );
        response.EnsureSuccessStatusCode();
        return (await response.JsonAsync()).GetProperty("id").GetGuid();
    }

    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    public static async Task<JsonElement> JsonAsync(this HttpClient client, string path)
    {
        using var response = await client.GetAsync(At(path));
        response.EnsureSuccessStatusCode();
        return await response.JsonAsync();
    }

    /// <summary>What went wrong: its code, or the codes of each field.</summary>
    public static async Task<string> ProblemAsync(this HttpResponseMessage response) =>
        await response.Content.ReadAsStringAsync();

    /// <summary>What later tasks do by a command: it is brought to a moment of its life by hand.</summary>
    public static Task BringToAsync(this BusinessesApp app, Guid business, string state)
    {
        var life = state switch
        {
            "closing" => "closed_at = now(), closes_on = now() + interval '30 days'",
            "suspended" => "suspended_at = now()",
            "archived" => "closed_at = now(), closes_on = now(), archived_at = now()",
            _ =>
                "closed_at = now(), closes_on = now(), archived_at = now(), erased_at = now(), primary_owner_id = NULL",
        };

        // Nobody owns what was erased.
        var owners = state is "erased"
            ? $"DELETE FROM businesses.owners WHERE business_id = '{business}';"
            : string.Empty;
        return app.ExecuteAsOwnerAsync(
            $"BEGIN; {owners} UPDATE businesses.businesses SET {life} WHERE id = '{business}'; COMMIT;"
        );
    }
}
