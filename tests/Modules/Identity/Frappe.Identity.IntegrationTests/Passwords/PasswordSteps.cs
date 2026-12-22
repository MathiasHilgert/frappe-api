using System.Text.Json;
using Frappe.Identity.IntegrationTests.Registrations;

namespace Frappe.Identity.IntegrationTests.Passwords;

internal static class PasswordSteps
{
    public const string Another = "otra frase muy distinta";

    public static Task<HttpResponseMessage> ForgetAsync(this HttpClient client, string email) =>
        client.PostAsJsonAsync(RegistrationSteps.At("v1/password-resets"), new { email });

    public static async Task<Guid> ForgottenAsync(this HttpClient client, string email)
    {
        using var response = await client.ForgetAsync(email);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("passwordResetId").GetGuid();
    }

    public static Task<HttpResponseMessage> ResetAsync(
        this HttpClient client,
        Guid reset,
        string code,
        string password = Another
    ) =>
        client.PostAsJsonAsync(
            RegistrationSteps.At($"v1/password-resets/{reset}/confirmation"),
            new { code, password }
        );

    public static Task<HttpResponseMessage> ChangePasswordAsync(this HttpClient client, string password = Another) =>
        client.PutAsJsonAsync(RegistrationSteps.At("v1/me/password"), new { password });

    public static Task<HttpResponseMessage> ProveAsync(
        this HttpClient client,
        string password = RegistrationSteps.Password
    ) =>
        client.PostAsJsonAsync(
            RegistrationSteps.At("v1/me/sessions/current/reauthentication/password"),
            new { password }
        );
}
