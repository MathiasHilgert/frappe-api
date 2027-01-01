using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Domain;
using Frappe.Translations.Contracts;
using Frappe.Translations.Contracts.Commands;

namespace Frappe.Branches.Application.Descriptions;

/// <summary>
/// Keeps what is asked for the description of a branch up to date with it. Every change of it calls this.
/// </summary>
internal sealed class DescriptionTranslator(
    ITranslationsFacade translations,
    ITextContext context,
    IBranchOptions options,
    IMessageSender sender
)
{
    /// <summary>
    /// Asks for what the text lacks now, in place of what it asked for before. Nothing is asked when it did not change:
    /// the version of the profile may not have grown, and the next change would come with the same one.
    /// </summary>
    public async ValueTask AskAsync(
        BranchProfile profile,
        BranchTypeCode type,
        TranslatedText? before,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.Description == before)
            return;

        if (
            profile.Description is { } written
            && await MissingAsync(written, cancellationToken) is { Count: > 0 } missing
        )
            Send(profile, written.Language, missing, await InContextAsync(type, written, cancellationToken));
        else if (before is not null)
            Withdraw(profile, before);
    }

    /// <summary>
    /// With no language it withdraws what may still wait for it, so that nobody pays for it. What it said is not
    /// repeated: it may have been taken away because it should not have been there.
    /// </summary>
    public void Withdraw(BranchProfile profile, TranslatedText gone)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(gone);
        Send(profile, gone.Language, [], []);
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
        BranchProfile profile,
        Locale language,
        IReadOnlyList<Locale> missing,
        IReadOnlyList<TextToTranslate> texts
    ) =>
        sender.Send(
            new TranslateTextsV1(
                Guid.CreateVersion7(),
                DescriptionSubject.Of(profile.Id),
                profile.Version,
                language.Value,
                [.. missing.Select(one => one.Value)],
                texts
            )
        );

    /// <summary>
    /// Its name is not said, nor where it is: they may be of a person, and this goes to somebody else's machine.
    /// </summary>
    private async ValueTask<IReadOnlyList<TextToTranslate>> InContextAsync(
        BranchTypeCode code,
        TranslatedText written,
        CancellationToken cancellationToken
    )
    {
        var language = written.Language;
        var type = (await options.FindTypeAsync(code, cancellationToken))!;
        return
        [
            new(
                "description",
                written.Original.Value,
                context.Description.For(language),
                [$"{context.TypeOfBranch.For(language)}: {type.Name.For(language)}"]
            ),
        ];
    }
}
