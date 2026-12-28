using Frappe.Platform.Contracts;

namespace Frappe.Translations.Contracts.Commands;

/// <summary>
/// Asks for texts in other languages, when it can wait. A minute after the last change of the subject they are translated,
/// and each language is answered on its own, with a <c>TextsTranslatedV1</c> or a <c>TranslationFailedV1</c>.
/// </summary>
/// <param name="RequestId">What the asker calls the request. It comes back in every answer.</param>
/// <param name="Subject">
/// Which text it is, starting with the module: <c>widgets.widget.description:7</c>. A request takes the place of the one
/// that waits for the same subject, so what changes on its own has one of its own.
/// </param>
/// <param name="Revision">
/// A number that grows with each change of the subject, such as the version of its aggregate. One that is not higher than
/// the last is ignored, because messages arrive in any order: never ask when nothing changed, or the next change would
/// come with the same number and be lost.
/// </param>
/// <param name="SourceLanguage">The language the texts are written in. It is never guessed.</param>
/// <param name="TargetLanguages">
/// To which languages. <see langword="null"/> is every one there is. An empty list is none: it withdraws the request that
/// waits for the subject, and nothing is answered.
/// </param>
/// <param name="Texts">
/// The texts, each with what it is and what surrounds it. None when it only withdraws another: what is taken away is not
/// sent once more.
/// </param>
[Command("translations.texts.translate")]
public sealed record TranslateTextsV1(
    Guid RequestId,
    string Subject,
    long Revision,
    string SourceLanguage,
    IReadOnlyList<string>? TargetLanguages,
    IReadOnlyList<TextToTranslate> Texts
) : IIntegrationCommand;
