using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Resend;

namespace Frappe.Platform.Notifications.Tests;

/// <summary>What the platform asks of Resend and how it reads the answers, over the real SDK and a scripted API.</summary>
public sealed class ResendChannelTests
{
    private static readonly Notification Email = new(new EmailRecipient("ana@example.test"), "Ready", "It is ready.");

    [Test]
    public async Task Email_IsSentWithItsKeyAndTheConfiguredSender()
    {
        using var api = new ScriptedApi(HttpStatusCode.OK, """{"id":"49a3999c-0ce1-4ea6-ab68-afcd6dc2e794"}""");

        var sent = await SendAsync(api);

        await Assert.That(sent.IsSuccess).IsTrue();
        await Assert.That(api.Address).IsEqualTo("https://api.resend.com/emails");
        await Assert.That(api.Key).IsEqualTo("message-1");
        await Assert.That(api.Token).IsEqualTo("re_token");
        using var body = JsonDocument.Parse(api.Body!);
        await Assert.That(body.RootElement.GetProperty("from").GetString()).IsEqualTo("Frappe <no-reply@frappe.test>");
        await Assert.That(body.RootElement.GetProperty("to")[0].GetString()).IsEqualTo("ana@example.test");
        await Assert.That(body.RootElement.GetProperty("subject").GetString()).IsEqualTo("Ready");
        await Assert.That(body.RootElement.GetProperty("text").GetString()).IsEqualTo("It is ready.");
        await Assert.That(body.RootElement.TryGetProperty("attachments", out _)).IsFalse();
    }

    [Test]
    public async Task DomainWithAccents_IsWrittenAsItIsLookedUp()
    {
        using var api = new ScriptedApi(HttpStatusCode.OK, """{"id":"49a3999c-0ce1-4ea6-ab68-afcd6dc2e794"}""");

        var sent = await SendAsync(api, Email with { To = new EmailRecipient("ana@peña.example") });

        await Assert.That(sent.IsSuccess).IsTrue();
        using var body = JsonDocument.Parse(api.Body!);
        await Assert.That(body.RootElement.GetProperty("to")[0].GetString()).IsEqualTo("ana@xn--pea-8ma.example");
    }

    [Test]
    public async Task Design_IsSentReadableWithoutAStyleElement_WithItsImage_NextToTheText()
    {
        using var api = new ScriptedApi(HttpStatusCode.OK, """{"id":"49a3999c-0ce1-4ea6-ab68-afcd6dc2e794"}""");
        var designed = Email with
        {
            Html = Html.Of(
                $"""
                <html><head><style>.big {"{"} font-size: 30px; {"}"}
                @media (prefers-color-scheme: dark) {"{"} .big {"{"} color: #ffffff; {"}"} {"}"}</style></head>
                <body><p class="big">{"Ready"}</p><img src="cid:logo"></body></html>
                """
            ),
            Images = [new InlineImage("logo", new byte[] { 1, 2, 3 })],
        };

        var sent = await SendAsync(api, designed);

        await Assert.That(sent.IsSuccess).IsTrue();

        using var body = JsonDocument.Parse(api.Body!);
        var html = body.RootElement.GetProperty("html").GetString()!;
        await Assert.That(html).Contains("style=\"font-size: 30px\"");
        await Assert.That(html).Contains("prefers-color-scheme: dark");
        await Assert.That(body.RootElement.GetProperty("text").GetString()).IsEqualTo("It is ready.");
        var image = body.RootElement.GetProperty("attachments")[0];
        await Assert.That(image.GetProperty("content_id").GetString()).IsEqualTo("logo");
        await Assert.That(image.GetProperty("content_type").GetString()).IsEqualTo("image/png");
    }

    [Test]
    public async Task KeyAlreadyUsedWithOtherText_MeansItWasSent()
    {
        using var api = Failing(HttpStatusCode.Conflict, "invalid_idempotent_request");

        await Assert.That((await SendAsync(api)).IsSuccess).IsTrue();
    }

    [Test]
    public async Task EmailTheProviderWillNeverAccept_IsRejected()
    {
        using var api = Failing(HttpStatusCode.UnprocessableEntity, "validation_error");

        await Assert.That((await SendAsync(api)).Error.Code).IsEqualTo(NotificationErrors.RejectedCode);
    }

    [Test]
    [Arguments(HttpStatusCode.Conflict, "concurrent_idempotent_requests")]
    [Arguments(HttpStatusCode.TooManyRequests, "rate_limit_exceeded")]
    [Arguments(HttpStatusCode.InternalServerError, "application_error")]
    [Arguments(HttpStatusCode.Forbidden, "invalid_api_key")]
    public async Task AnythingElse_IsThrown_SoTheMessageIsRetried(HttpStatusCode status, string name)
    {
        using var api = Failing(status, name);

        var send = async () => await SendAsync(api);

        await Assert.That(send).Throws<ResendException>();
    }

    private static ScriptedApi Failing(HttpStatusCode status, string name) =>
        new(status, $$"""{"statusCode":{{(int)status}},"name":"{{name}}","message":"no"}""");

    [SuppressMessage("Frappe", "FRAPPE1006", Justification = "The test is about the channel itself.")]
    private static async Task<Result> SendAsync(ScriptedApi api, Notification? email = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([
                new($"{EmailOptions.Section}:Provider", "Resend"),
                new($"{EmailOptions.Section}:From", "no-reply@frappe.test"),
                new($"{EmailOptions.Section}:FromName", "Frappe"),
                new($"{EmailOptions.Section}:ApiToken", "re_token"),
            ])
            .Build();
        var services = new ServiceCollection().AddFrappeNotifications(configuration);
        services
            .AddHttpClient(NotificationsServiceCollectionExtensions.EmailClient)
            .ConfigurePrimaryHttpMessageHandler(() => api);
        await using var provider = services.BuildServiceProvider();
        return await provider
            .GetRequiredService<INotificationChannel>()
            .SendAsync("message-1", email ?? Email, CancellationToken.None);
    }

    private sealed class ScriptedApi(HttpStatusCode status, string answer) : HttpMessageHandler
    {
        public string? Address { get; private set; }

        public string? Key { get; private set; }

        public string? Token { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Address = request.RequestUri!.AbsoluteUri;
            Key = request.Headers.GetValues("Idempotency-Key").Single();
            Token = request.Headers.Authorization?.Parameter;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(answer, Encoding.UTF8, "application/json"),
            };
        }
    }
}
