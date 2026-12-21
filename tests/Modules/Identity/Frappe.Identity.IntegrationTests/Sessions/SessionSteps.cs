using System.Net.Http.Headers;
using System.Text.Json;
using Frappe.Identity.IntegrationTests.Registrations;

namespace Frappe.Identity.IntegrationTests.Sessions;

/// <summary>What somebody with an account does.</summary>
internal static class SessionSteps
{
    /// <summary>A person with an account, and the client that holds their first session.</summary>
    public static async Task<Person> SignedUpAsync(this IdentityApp app, string prefix = "", string language = "en")
    {
        var email = RegistrationSteps.NewAddress(prefix);
        using var client = app.Http();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);
        var registration = await client.RegisteredAsync(email);
        using var confirmed = await client.ConfirmAsync(registration, await app.CodeAsync(email));
        confirmed.EnsureSuccessStatusCode();
        return new(registration, email, app.With(await confirmed.TokenAsync()));
    }

    public static HttpClient With(this IdentityApp app, string token)
    {
        var client = app.Http();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static Task<HttpResponseMessage> SignInAsync(this HttpClient client, string email, string password) =>
        client.PostAsJsonAsync(RegistrationSteps.At("v1/sessions/password"), new { email, password });

    /// <summary>Another session of the same person, on a device.</summary>
    public static async Task<HttpClient> SignedInAsync(this IdentityApp app, Person person, string device)
    {
        using var client = app.Http();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(device);
        using var opened = await client.SignInAsync(person.Email, RegistrationSteps.Password);
        opened.EnsureSuccessStatusCode();
        return app.With(await opened.TokenAsync());
    }

    public static async Task<string> TokenAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

    public static async Task<IReadOnlyList<JsonElement>> SessionsAsync(this HttpClient client)
    {
        var page = await client.GetFromJsonAsync<JsonElement>(RegistrationSteps.At("v1/me/sessions"));
        return [.. page.GetProperty("items").EnumerateArray()];
    }

    /// <summary>Whether the session still works.</summary>
    public static async Task<bool> IsSignedInAsync(this HttpClient client)
    {
        using var response = await client.GetAsync(RegistrationSteps.At("v1/me/sessions"));
        return response.IsSuccessStatusCode;
    }

    internal sealed record Person(Guid Id, string Email, HttpClient Client);
}
