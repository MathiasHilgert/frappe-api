using System.Net;
using Frappe.Translations.Application.Texts;
using Frappe.Translations.Domain.Texts;
using Frappe.Translations.Infrastructure.DeepL;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Frappe.Translations.IntegrationTests;

/// <summary>What the module makes of each answer of DeepL.</summary>
public sealed class DeepLGatewayTests
{
    private readonly DeepLServer _server = new();
    private readonly WrittenLog _log = new();

    [Test]
    [Arguments(400, "Rejected")]
    [Arguments(404, "Rejected")]
    [Arguments(413, "Rejected")]
    [Arguments(401, "Unavailable")]
    [Arguments(403, "Unavailable")]
    [Arguments(429, "Unavailable")]
    [Arguments(456, "Unavailable")]
    [Arguments(500, "Unavailable")]
    [Arguments(529, "Unavailable")]
    public async Task Refusal_SaysWhetherAskingLaterIsWorthIt_AndIsLoggedWithoutTheText(int status, string reason)
    {
        _server.Answers = (HttpStatusCode)status;

        var answer = await AskAsync();

        await Assert.That(answer.Failure.ToString()).IsEqualTo(reason);
        await Assert.That(_log.Text).Contains(status.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await Assert.That(_log.Text).Contains(DeepLServer.Trace);
        await Assert.That(_log.Text).DoesNotContain("Entrada");
        await Assert.That(_log.Text).DoesNotContain(DeepLServer.Key);
    }

    [Test]
    [Arguments(403, true)]
    [Arguments(456, true)]
    [Arguments(429, false)]
    public async Task WhatOnlyAPersonFixes_IsAnError(int status, bool isError)
    {
        _server.Answers = (HttpStatusCode)status;

        await AskAsync();

        await Assert.That(_log.Text.StartsWith("Error", StringComparison.Ordinal)).IsEqualTo(isError);
    }

    [Test]
    [Arguments("{}", "Rejected")]
    [Arguments("""{"translations":[]}""", "Rejected")]
    [Arguments("""{"translations":[{"text":""}]}""", "Rejected")]
    [Arguments("""{"translations":[{"text":"one"},{"text":"another"}]}""", "Rejected")]
    [Arguments("not json", "Unavailable")]
    public async Task AnswerThatIsNotOneOfEachText_IsNotPaidForAgain_AndOneNobodyCanReadIsNoAnswer(
        string said,
        string reason
    )
    {
        _server.Says = said;

        var answer = await AskAsync();

        await Assert.That(answer.Failure.ToString()).IsEqualTo(reason);
        await Assert.That(_log.Text).IsNotEmpty();
    }

    [Test]
    public async Task LettersThatAreNotEnglish_TakeTheRoomTheyWeigh()
    {
        var answer = await AskAsync(text: "Жаркое ñandú");

        await Assert.That(answer.Failure).IsNull();
        await Assert.That(_server.Calls.Single().Body).Contains("Жаркое ñandú");
    }

    [Test]
    [Arguments("""{"character_count":800000,"character_limit":1000000}""", 0.8)]
    [Arguments("""{"character_count":800000,"character_limit":1000000000000}""", null)]
    [Arguments("""{"character_count":0,"character_limit":0}""", null)]
    [Arguments("not json", null)]
    public async Task Balance_IsTheShareThatIsUsed_AndThereIsNoneWithoutALimit(string said, double? share)
    {
        _server.Says = said;

        await Assert
            .That(await WithAsync(DeepLServer.Key, gateway => gateway.UsedAsync(CancellationToken.None)))
            .IsEqualTo(share);
    }

    [Test]
    public async Task Balance_IsUnknown_WhenDeepLDoesNotAnswer_OrThereIsNoKey()
    {
        _server.Says = """{"character_count":1,"character_limit":2}""";
        var keyless = await WithAsync(null, gateway => gateway.UsedAsync(CancellationToken.None));
        _server.Answers = HttpStatusCode.InternalServerError;
        var down = await WithAsync(DeepLServer.Key, gateway => gateway.UsedAsync(CancellationToken.None));

        await Assert.That(keyless).IsNull();
        await Assert.That(down).IsNull();
        await Assert.That(_log.Text).Contains("500");
    }

    [Test]
    public async Task WithoutAKey_NothingIsAsked()
    {
        var answer = await AskAsync(key: null);

        await Assert.That(answer.Failure).IsEqualTo(FailureReason.Unavailable);
        await Assert.That(_server.Calls).IsEmpty();
        await Assert.That(_log.Text).Contains("no key");
    }

    [Test]
    public async Task EveryLanguageItSaysItGives_IsOneDeepLTakes()
    {
        var languages = await WithAsync(DeepLServer.Key, gateway => Task.FromResult(gateway.Languages));
        foreach (var language in languages)
            await Assert.That((await AskAsync(to: language.Value)).Failure).IsNull();

        await Assert.That(string.Join(',', languages)).IsEqualTo("de,en,es,fr,it,pt,pt-BR");
    }

    [Test]
    [Arguments("a-key:fx", "https://api-free.deepl.com/")]
    [Arguments("a-key", "https://api.deepl.com/")]
    public async Task Address_GoesWithTheKey(string key, string address)
    {
        DeepLOptions options = new() { ApiKey = key };

        options.CompleteAddress();

        await Assert.That(options.BaseAddress).IsEqualTo(new Uri(address));
        await Assert.That(new DeepLOptionsValidator().Validate(null, options).Succeeded).IsTrue();
    }

    [Test]
    [Arguments("https://deepl.test/", "a-key", true)]
    [Arguments("https://deepl.test/", null, true)]
    [Arguments("http://deepl.test/", "a-key", false)]
    [Arguments("https://deepl.test/", "a-key\n", false)]
    [Arguments("https://deepl.test/", "a key", false)]
    public async Task DeepL_IsReachedOverTlsOnly_WithAKeyThatFitsAHeader(string address, string? key, bool isValid)
    {
        DeepLOptions options = new() { BaseAddress = new(address), ApiKey = key };

        await Assert.That(new DeepLOptionsValidator().Validate(null, options).Succeeded).IsEqualTo(isValid);
    }

    private async Task<T> WithAsync<T>(string? key, Func<DeepLGateway, Task<T>> ask)
    {
        ServiceCollection services = new();
        services
            .AddHttpClient(nameof(DeepLGateway), client => client.BaseAddress = new(DeepLServer.Address))
            .ConfigurePrimaryHttpMessageHandler(() => new DeepLServer.Wire(_server));
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(DeepLGateway));
        return await ask(new(client, Options.Create(new DeepLOptions { ApiKey = key }), _log));
    }

    private Task<ProviderAnswer> AskAsync(string? key = DeepLServer.Key, string to = "en", string text = "Entrada") =>
        WithAsync(key, gateway =>
            gateway.TranslateAsync(
                new(
                    Locale.Create(to is "es" ? "en" : "es").Value,
                    Locale.Create(to).Value,
                    TextContext.Create("Nombre de un plato", ["Categoría: Entradas"]).Value,
                    [text]
                ),
                CancellationToken.None
            )
        );

    private sealed class WrittenLog : ILogger<DeepLGateway>
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _lines = new();

        public string Text => string.Join('\n', _lines);

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => _lines.Enqueue($"{logLevel}: {formatter(state, exception)} {exception}");
    }
}
