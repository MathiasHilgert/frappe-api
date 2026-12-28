using System.Text.Json;
using System.Text.RegularExpressions;
using Frappe.Platform.Testing;

namespace Frappe.Identity.IntegrationTests.Registrations;

/// <summary>What Martina does, over HTTP and reading her mail.</summary>
internal static partial class RegistrationSteps
{
    public const string Password = "una frase cualquiera";

    /// <summary>An address nobody else uses.</summary>
    public static string NewAddress(string prefix = "") => $"{prefix}{Guid.NewGuid():N}@example.com";

    public static async Task<HttpResponseMessage> RegisterAsync(
        this HttpClient client,
        string email,
        string password = Password,
        string? givenName = "Martina",
        string terms = "0"
    ) =>
        await client.PostAsJsonAsync(
            At("v1/registrations"),
            new
            {
                givenName,
                familyName = "Gómez",
                email,
                password,
                accepted = new { terms, privacy = "0" },
            }
        );

    /// <summary>Somebody follows a link of another module and registers with it.</summary>
    public static Task<HttpResponseMessage> RegisterInvitedAsync(
        this HttpClient client,
        string token,
        string password = Password,
        string terms = "0"
    ) =>
        client.PostAsJsonAsync(
            At("v1/invited-registrations"),
            new
            {
                token,
                givenName = "Martín",
                password,
                accepted = new { terms, privacy = "0" },
            }
        );

    /// <summary>The token of a link that another module sent to that address.</summary>
    public static string LinkTo(this IdentityApp app, string email)
    {
        var token = Guid.NewGuid().ToString("N");
        app.Links[token] = email;
        return token;
    }

    public static async Task<Guid> RegisteredAsync(this HttpClient client, string email, string password = Password)
    {
        using var response = await client.RegisterAsync(email, password);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("registrationId").GetGuid();
    }

    public static Task<HttpResponseMessage> ConfirmAsync(this HttpClient client, Guid registration, string code) =>
        client.PostAsJsonAsync(At($"v1/registrations/{registration}/confirmation"), new { code });

    public static Task<HttpResponseMessage> AskAgainAsync(this HttpClient client, Guid registration) =>
        client.PostAsync(At($"v1/registrations/{registration}/codes"), content: null);

    /// <summary>Waits until the address has that many mails, and gives them, the newest first.</summary>
    public static async Task<IReadOnlyList<DeliveredEmail>> MailsAsync(this FrappeApp app, string email, int count = 1)
    {
        IReadOnlyList<DeliveredEmail> mails = [];
        await FrappeApp.WaitUntilAsync(
            async () => (mails = await app.Mailbox.ReadAsync(email)).Count >= count,
            $"{count} mails arrive"
        );
        return mails;
    }

    /// <summary>
    /// The code of the newest mail that has one, as its reader sees it in the subject. A notice may arrive before or
    /// after it.
    /// </summary>
    public static async Task<string> CodeAsync(this FrappeApp app, string email, int mails = 1) =>
        (await app.MailsAsync(email, mails))
            .Select(mail => Digits().Match(mail.Subject))
            .First(code => code.Success)
            .Value;

    /// <summary>Another code than that one.</summary>
    public static string Wrong(string code) =>
        string.Equals(code, "000000", StringComparison.Ordinal) ? "000001" : "000000";

    public static async Task<string> CodeOfProblemAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    public static Uri At(string route) => new(route, UriKind.Relative);

    [GeneratedRegex("[0-9]{6}", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Digits();
}
