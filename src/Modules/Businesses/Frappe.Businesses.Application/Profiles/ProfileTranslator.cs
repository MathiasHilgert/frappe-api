using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Domain;
using Frappe.Translations.Contracts;
using Frappe.Translations.Contracts.Commands;

namespace Frappe.Businesses.Application.Profiles;

/// <summary>Keeps what is asked for the texts of a profile up to date with them. Every change of them calls this.</summary>
internal sealed class ProfileTranslator(
    ITranslationsFacade translations,
    ITextContext context,
    IBusinessTypes types,
    IMessageSender sender
)
{
    /// <summary>
    /// Asks for what each text lacks now, in place of what it asked for before. Nothing is asked of one that did not
    /// change: the version of the profile may not have grown, and the next change would come with the same one.
    /// </summary>
    public async ValueTask AskAsync(Profile profile, ProfileTexts before, CancellationToken cancellationToken)
    {
        ProfileText[] changed =
        [
            .. Enum.GetValues<ProfileText>().Where(text => profile.Written(text) != before.Written(text)),
        ];
        if (changed.Length == 0)
            return;

        IReadOnlyList<LocalizedText>? names = null;
        foreach (var text in changed)
        {
            if (
                profile.Written(text) is { } written
                && await MissingAsync(written, cancellationToken) is { Count: > 0 } missing
            )
            {
                names ??= await types.NamesOfAsync([profile.MainType, .. profile.OtherTypes], cancellationToken);
                Send(profile, text, written.Language, missing, InContext(text, written, names));
            }
            else if (before.Written(text) is { } gone)
            {
                // With no language it withdraws what may still wait for it, so that nobody pays for it. What it said is
                // not repeated: it may have been taken away because it should not have been there.
                Send(profile, text, gone.Language, [], []);
            }
        }
    }

    private async ValueTask<IReadOnlyList<Locale>> MissingAsync(
        TranslatedText text,
        CancellationToken cancellationToken
    )
    {
        var languages = await translations.ListLanguagesAsync(text.Language.Value, cancellationToken);
        return text.MissingFrom(languages.Value.Select(tag => Locale.Create(tag).Value));
    }

    private void Send(
        Profile profile,
        ProfileText text,
        Locale language,
        IReadOnlyList<Locale> missing,
        IReadOnlyList<TextToTranslate> texts
    ) =>
        sender.Send(
            new TranslateTextsV1(
                Guid.CreateVersion7(),
                ProfileSubject.Of(text, profile.Id),
                profile.Version,
                language.Value,
                [.. missing.Select(one => one.Value)],
                texts
            )
        );

    /// <summary>
    /// The name of the business is not said: it may be the one of a person, and this goes to somebody else's machine.
    /// </summary>
    private IReadOnlyList<TextToTranslate> InContext(
        ProfileText text,
        TranslatedText written,
        IReadOnlyList<LocalizedText> typeNames
    )
    {
        var language = written.Language;
        var names = string.Join(", ", typeNames.Select(name => name.For(language)));
        return
        [
            new(
                text is ProfileText.Phrase ? "phrase" : "description",
                written.Original.Value,
                context.KindOf(text).For(language),
                [$"{context.TypeOfBusiness.For(language)}: {names}"]
            ),
        ];
    }
}
