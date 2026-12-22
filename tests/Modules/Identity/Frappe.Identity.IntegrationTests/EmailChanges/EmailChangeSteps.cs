using System.Text.Json;
using Frappe.Identity.IntegrationTests.Registrations;
using Frappe.Identity.IntegrationTests.Sessions;

namespace Frappe.Identity.IntegrationTests.EmailChanges;

internal static class EmailChangeSteps
{
    public static Task<HttpResponseMessage> AskForAsync(this HttpClient client, string email) =>
        client.PostAsJsonAsync(RegistrationSteps.At("v1/me/email-changes"), new { email });

    public static async Task<Guid> AskedForAsync(this HttpClient client, string email)
    {
        using var response = await client.AskForAsync(email);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("emailChangeId").GetGuid();
    }

    public static Task<HttpResponseMessage> ConfirmEmailAsync(this HttpClient client, Guid change, string code) =>
        client.PostAsJsonAsync(RegistrationSteps.At($"v1/me/email-changes/{change}/confirmation"), new { code });

    /// <summary>The person has that address from now on.</summary>
    public static async Task MovedAsync(this IdentityApp app, SessionSteps.Person person, string email)
    {
        var change = await person.Client.AskedForAsync(email);
        using var confirmed = await person.Client.ConfirmEmailAsync(change, await app.CodeAsync(email));
        confirmed.EnsureSuccessStatusCode();
    }
}
