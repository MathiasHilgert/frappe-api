using System.Net;
using Frappe.Translations.Application.Texts.TranslateNow;
using Frappe.Translations.Contracts;

namespace Frappe.Translations.IntegrationTests;

/// <summary>What is counted, and what the alerts of the module look at.</summary>
[ClassDataSource<TranslationsApp>(Shared = SharedType.PerTestSession), NotInParallel(nameof(RequestTests))]
public sealed class MetricTests(TranslationsApp app)
{
    [After(Test)]
    public void AnswerAgain()
    {
        app.DeepL.Answers = null;
        app.DeepL.Says = null;
    }

    [Test]
    public async Task CharactersPaid_AreThoseSentToTheTranslator_AndWhatIsRememberedCostsNothing()
    {
        var text = $"Flan {Guid.NewGuid():N}";
        using MetricRecorder paid = new("frappe.translations.characters.paid");

        await AskAsync(text);
        await AskAsync(text);

        var measured = paid.Measurements.Single();
        await Assert.That(measured.Value).IsEqualTo(text.Length);
        await Assert.That(measured.Labels["frappe.translations.language"]).IsEqualTo("en");
        await Assert.That(measured.Labels["frappe.translations.asker"]).IsEqualTo("translations");
        await Assert.That(string.Join(' ', measured.Labels.Values)).DoesNotContain("Flan");
    }

    [Test]
    public async Task CallThatFails_IsMeasuredByItsOutcome_AndIsNotPaid()
    {
        app.DeepL.Answers = HttpStatusCode.TooManyRequests;
        using MetricRecorder calls = new("frappe.translations.call");

        await AskAsync($"Flan {Guid.NewGuid():N}");

        await Assert
            .That(calls.Measurements.Single().Labels["frappe.translations.outcome"])
            .IsEqualTo(LanguageTranslation.Unavailable);
    }

    [Test]
    public async Task Balance_IsLookedAtByTheJob()
    {
        app.DeepL.Says = """{"character_count":850000,"character_limit":1000000}""";
        using MetricRecorder used = new("frappe.translations.balance.used", everywhere: true);

        await app.Launcher.RunAsync(
            "translations.check_balance",
            new DateTimeOffset(2026, 12, 25, 12, 20, 0, TimeSpan.Zero),
            CancellationToken.None
        );

        await Assert.That(used.Measurements.Select(one => one.Value)).Contains(0.85);
    }

    private async Task AskAsync(string text) =>
        await app.SystemFor(await app.NewTenantAsync())
            .RunAsync<TranslateNow, ICommandHandler<TranslateNow, Result<Translated>>, Result>(
                async (services, token) =>
                {
                    var answer = await services
                        .GetRequiredService<ITranslationsFacade>()
                        .TranslateAsync(
                            "es",
                            ["en"],
                            [new("name", text, "Nombre de un plato", ["Categoría: Postres"])],
                            token
                        );
                    return answer.IsFailure ? answer.Error : Result.Success;
                }
            );
}
