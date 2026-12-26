using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Translations.Application;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Application.Texts;
using Frappe.Translations.Application.Texts.TranslateNow;
using Frappe.Translations.Contracts;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Presentation;

internal sealed class TranslationsFacade(
    ICommandHandler<TranslateNow, Result<Translated>> translate,
    ITranslationProvider provider,
    TranslationSettings settings
) : ITranslationsFacade
{
    public ValueTask<Result<IReadOnlyList<string>>> ListLanguagesAsync(
        string sourceLanguage,
        CancellationToken cancellationToken
    )
    {
        var from = Locale.Create(sourceLanguage);
        return ValueTask.FromResult<Result<IReadOnlyList<string>>>(
            from.IsFailure
                ? from.Error
                : TargetLanguages.Of(from.Value, provider.Languages).Select(one => one.Value).ToArray()
        );
    }

    public async ValueTask<Result<IReadOnlyList<LanguageTranslation>>> TranslateAsync(
        string sourceLanguage,
        IReadOnlyList<string>? targetLanguages,
        IReadOnlyList<TextToTranslate> texts,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(texts);
        var batch = Requested.Batch(sourceLanguage, texts, settings.Limits);
        if (batch.IsFailure)
            return batch.Error;

        var languages = Requested.Languages(targetLanguages);
        if (languages.IsFailure)
            return languages.Error;

        var translated = await translate.Handle(new(batch.Value, languages.Value), cancellationToken);
        if (translated.IsFailure)
            return translated.Error;

        LanguageTranslation[] answer = [.. translated.Value.Languages.Select(one => Seen(batch.Value, one))];
        return answer;
    }

    private static LanguageTranslation Seen(TextBatch batch, LanguageOutcome outcome) =>
        new(
            outcome.Language.Value,
            [
                .. batch
                    .Texts.Where(text => outcome.Texts.ContainsKey(text.Key))
                    .Select(text => new TranslatedItem(
                        text.Key,
                        outcome.Texts[text.Key],
                        TranslatedText.FingerprintOf(batch.Language, text.Text)
                    )),
            ],
            outcome.Failure switch
            {
                null => null,
                FailureReason.NotSupported => LanguageTranslation.NotSupported,
                FailureReason.Rejected => LanguageTranslation.Rejected,
                _ => LanguageTranslation.Unavailable,
            }
        );
}
