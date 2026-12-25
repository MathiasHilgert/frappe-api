using Frappe.Platform.Primitives;

namespace Frappe.Translations.Contracts;

/// <summary>
/// Translates the texts of other modules for somebody who is waiting. It keeps none: whoever asks keeps its own, in a
/// <c>TranslatedText</c>. What can wait is asked with a message.
/// </summary>
public interface ITranslationsFacade
{
    /// <summary>The languages a text of this one is translated to. Ask for those it still lacks, and pay for no other.</summary>
    ValueTask<Result<IReadOnlyList<string>>> ListLanguagesAsync(
        string sourceLanguage,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Translates within a few seconds, and tries once. A language that fails holds back none of the others. Call it with
    /// no unit of work open, from a handler marked <c>[ExternalEffect]</c>: it throws otherwise.
    /// </summary>
    /// <param name="sourceLanguage">The language the texts are written in. It is never guessed.</param>
    /// <param name="targetLanguages">To which languages; <see langword="null"/> is every one there is.</param>
    /// <param name="texts">The texts, each with what it is and what surrounds it.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    ValueTask<Result<IReadOnlyList<LanguageTranslation>>> TranslateAsync(
        string sourceLanguage,
        IReadOnlyList<string>? targetLanguages,
        IReadOnlyList<TextToTranslate> texts,
        CancellationToken cancellationToken
    );
}
