using System.Net;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure.Passwords;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.UnitTests.Passwords;

public sealed class LeakedPasswordsGatewayTests
{
    // SHA-1 of "password12": 5 characters leave, and the other 35 are looked for here.
    private const string Prefix = "10C28";
    private const string Rest = "F9CF0668595D45C1090A7B4A2AE98EDFA58";

    private static readonly NewPassword Password = NewPassword.Create("password12").Value;

    [Test]
    public async Task Password_IsLeaked_WhenTheRestOfItsHashIsInTheAnswer()
    {
        using Wire wire = new($"0018A45C4D1DEF81644B54AB7F969B88D65:3\r\n{Rest}:42\r\n");

        await Assert.That(await AskAsync(wire)).IsTrue();
    }

    [Test]
    [Arguments("0018A45C4D1DEF81644B54AB7F969B88D65:3")]
    [Arguments("")]
    [Arguments("<html>something else</html>")]
    public async Task Password_IsNotLeaked_WhenItIsNotThere(string answer)
    {
        using Wire wire = new(answer);

        await Assert.That(await AskAsync(wire)).IsFalse();
    }

    [Test]
    public async Task HashThatWasSeenNoTime_IsOnlyPadding()
    {
        using Wire wire = new($"{Rest}:0");

        await Assert.That(await AskAsync(wire)).IsFalse();
    }

    [Test]
    public async Task Service_IsToldFiveCharacters_AndNothingElse()
    {
        using Wire wire = new(string.Empty);

        await AskAsync(wire);

        await Assert.That(wire.Asked).IsEqualTo($"https://leaks.test/range/{Prefix}");
        await Assert.That(wire.IsPadded).IsTrue();
    }

    [Test]
    [Arguments(HttpStatusCode.InternalServerError)]
    [Arguments(HttpStatusCode.TooManyRequests)]
    public async Task ServiceThatFails_StopsNobody(HttpStatusCode status)
    {
        using Wire wire = new($"{Rest}:42") { Status = status };

        await Assert.That(await AskAsync(wire)).IsFalse();
    }

    [Test]
    public async Task ServiceThatNeverAnswers_StopsNobody()
    {
        using Wire wire = new($"{Rest}:42") { NeverAnswers = true };

        await Assert.That(await AskAsync(wire)).IsFalse();
    }

    [Test]
    public async Task CallerWhoGivesUp_IsNotAnswered()
    {
        using CancellationTokenSource gone = new();
        await gone.CancelAsync();
        using Wire wire = new(string.Empty) { NeverAnswers = true };

        await Assert.That(async () => await AskAsync(wire, gone.Token)).Throws<OperationCanceledException>();
    }

    private static async Task<bool> AskAsync(Wire wire, CancellationToken cancellationToken = default)
    {
        ServiceCollection services = new();
        services.AddHttpClient("leaks").ConfigurePrimaryHttpMessageHandler(() => wire);
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("leaks");
        client.BaseAddress = new("https://leaks.test/");
        LeakedPasswordsGateway gateway = new(
            client,
            Options.Create(new LeakedPasswordsOptions { Timeout = TimeSpan.FromMilliseconds(200) }),
            NullLogger<LeakedPasswordsGateway>.Instance
        );
        return await gateway.HasAsync(Password, cancellationToken);
    }

    private sealed class Wire(string answer) : HttpMessageHandler
    {
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;

        public bool NeverAnswers { get; init; }

        public string? Asked { get; private set; }

        public bool IsPadded { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Asked = request.RequestUri!.AbsoluteUri;
            IsPadded = request.Headers.Contains("Add-Padding");
            if (NeverAnswers)
            {
                TaskCompletionSource never = new(TaskCreationOptions.RunContinuationsAsynchronously);
                await using var given = cancellationToken.Register(() => never.TrySetCanceled(cancellationToken));
                await never.Task;
            }

            return new(Status) { Content = new StringContent(answer) };
        }
    }
}
