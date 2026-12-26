using Frappe.Translations.Application.Texts.TranslateNow;
using Frappe.Translations.Contracts;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.IntegrationTests;

/// <summary>What another module gets when it asks on the spot.</summary>
[ClassDataSource<TranslationsApp>(Shared = SharedType.PerTestSession)]
public sealed class FacadeTests(TranslationsApp app)
{
    private static readonly string[] Everything = ["de", "en", "fr", "it", "pt", "pt-BR"];

    [Test]
    public async Task Text_IsTranslatedToEveryLanguage_WithItsContext_AndSaysOfWhichOriginal()
    {
        var answer = await AskAsync(
            (translations, token) => translations.TranslateAsync("es-AR", null, [Dish("Entrada de la casa")], token)
        );

        var english = answer.Value.Single(one => one.Language is "en");
        var original = TranslatedText.FingerprintOf(
            Locale.Create("es-AR").Value,
            TranslatableText.Create("Entrada de la casa").Value
        );
        await Assert.That(answer.Value.Select(one => one.Language)).IsEquivalentTo(Everything);
        await Assert.That(answer.Value.Select(one => one.Failure)).ContainsOnly(failure => failure is null);
        await Assert
            .That(english.Texts.Single())
            .IsEqualTo(new TranslatedItem("name", "EN-US: Entrada de la casa", original));
        var call = app.DeepL.CallsOf("Entrada de la casa").Single(one => one.To is "EN-US");
        await Assert.That(call.Address).IsEqualTo($"{DeepLServer.Address}v2/translate");
        await Assert.That(call.Authorization).IsEqualTo($"DeepL-Auth-Key {DeepLServer.Key}");
        await Assert.That(call.From).IsEqualTo("ES");
        await Assert
            .That(call.Context)
            .IsEqualTo("Nombre de un plato en una carta. Categoría: Entradas. Restaurante de cocina argentina.");
    }

    [Test]
    public async Task WhatOneBusinessPaidFor_IsNotPaidAgainByAnother()
    {
        ValueTask<Result<IReadOnlyList<LanguageTranslation>>> Ask(
            ITranslationsFacade translations,
            CancellationToken token
        ) => translations.TranslateAsync("es", ["en"], [Dish("Locro")], token);

        var first = await AskAsync(Ask);
        var second = await AskAsync(Ask);

        await Assert.That(second.Value[0].Texts.Single()).IsEqualTo(first.Value[0].Texts.Single());
        await Assert.That(app.DeepL.CallsOf("Locro").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Languages_AreThoseOfAnotherTongue_AndOneNobodyGivesIsSaid()
    {
        var languages = await AskAsync((translations, token) => translations.ListLanguagesAsync("es-AR", token));
        var answer = await AskAsync(
            (translations, token) => translations.TranslateAsync("es", ["ja", "en"], [Dish("Humita")], token)
        );

        await Assert.That(languages.Value).IsEquivalentTo(Everything);
        await Assert.That(answer.Value[0].Failure).IsEqualTo(LanguageTranslation.NotSupported);
        await Assert.That(answer.Value[0].Texts).IsEmpty();
        await Assert.That(answer.Value[1].Failure).IsNull();
    }

    [Test]
    public async Task WhatIsMissing_IsRefused_AndNothingIsPaid()
    {
        async Task<string> RefusedAsync(string from, IReadOnlyList<string>? to, params TextToTranslate[] texts) =>
            (await AskAsync((translations, token) => translations.TranslateAsync(from, to, texts, token))).Error.Code;

        var alone = new TextToTranslate("name", "Mazamorra", "Nombre de un plato", []);
        var nothing = Dish("Mazamorra") with { Kind = string.Empty };

        await Assert.That(await RefusedAsync("es", null, alone)).IsEqualTo(TextContext.SurroundingMissingCode);
        await Assert.That(await RefusedAsync("es", null, nothing)).IsEqualTo(TextContext.KindBlankCode);
        await Assert.That(await RefusedAsync("es", null)).IsEqualTo(TextBatch.EmptyCode);
        await Assert.That(await RefusedAsync("es", null, Dish(" "))).IsEqualTo(TranslatableText.BlankCode);
        await Assert.That(await RefusedAsync("e", null, Dish("Mazamorra"))).IsEqualTo(Locale.InvalidCode);
        await Assert.That(await RefusedAsync("es", ["e"], Dish("Mazamorra"))).IsEqualTo(Locale.InvalidCode);
        await Assert.That(app.DeepL.CallsOf("Mazamorra")).IsEmpty();
    }

    [Test]
    public async Task ModuleThatAsksInsideItsTransaction_IsRefused_AndNothingIsPaid()
    {
        var tenant = await app.NewTenantAsync();
        InvalidOperationException? refused = null;
        await app.SystemFor(tenant)
            .RunAsync<TranslateNow, ICommandHandler<TranslateNow, Result<Translated>>, Result>(
                async (services, token) =>
                    await services
                        .GetRequiredService<IUnitOfWorkScope>()
                        .RunAsync(
                            async inner =>
                            {
                                try
                                {
                                    var answer = await services
                                        .GetRequiredService<ITranslationsFacade>()
                                        .TranslateAsync("es", null, [Dish("Carbonada")], inner);
                                    return answer.IsFailure ? answer.Error : Result.Success;
                                }
                                catch (InvalidOperationException exception)
                                {
                                    refused = exception;
                                }

                                return Result.Success;
                            },
                            writesInbox: false,
                            token
                        )
            );

        await Assert.That(refused!.Message).Contains("[ExternalEffect]");
        await Assert.That(app.DeepL.CallsOf("Carbonada")).IsEmpty();
    }

    private static TextToTranslate Dish(string name) =>
        new(
            "name",
            name,
            "Nombre de un plato en una carta",
            ["Categoría: Entradas", "Restaurante de cocina argentina"]
        );

    /// <summary>Asks the way another module does, from a handler that opens no unit of work, for a new business.</summary>
    private async Task<T> AskAsync<T>(Func<ITranslationsFacade, CancellationToken, ValueTask<T>> ask)
    {
        T? answer = default;
        var outcome = await app.SystemFor(await app.NewTenantAsync())
            .RunAsync<TranslateNow, ICommandHandler<TranslateNow, Result<Translated>>, Result>(
                async (services, token) =>
                {
                    answer = await ask(services.GetRequiredService<ITranslationsFacade>(), token);
                    return Result.Success;
                }
            );
        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        return answer!;
    }
}
