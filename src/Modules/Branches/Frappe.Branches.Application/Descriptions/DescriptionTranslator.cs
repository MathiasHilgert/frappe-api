using Frappe.Branches.Application.Ports;
using Frappe.Branches.Domain.Branches;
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
    /// the version of the branch may not have grown, and the next change would come with the same one.
    /// </summary>
    public async ValueTask AskAsync(Branch branch, TranslatedText? before, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(branch);
        if (branch.Description == before)
            return;

        if (
            branch.Description is { } written
            && await MissingAsync(written, cancellationToken) is { Count: > 0 } missing
        )
            Send(branch, written.Language, missing, await InContextAsync(branch, written, cancellationToken));
        else if (before is not null)
            Withdraw(branch, before);
    }

    /// <summary>
    /// With no language it withdraws what may still wait for it, so that nobody pays for it. What it said is not
    /// repeated: it may have been taken away because it should not have been there.
    /// </summary>
    public void Withdraw(Branch branch, TranslatedText gone)
    {
        ArgumentNullException.ThrowIfNull(branch);
        ArgumentNullException.ThrowIfNull(gone);
        Send(branch, gone.Language, [], []);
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
        Branch branch,
        Locale language,
        IReadOnlyList<Locale> missing,
        IReadOnlyList<TextToTranslate> texts
    ) =>
        sender.Send(
            new TranslateTextsV1(
                Guid.CreateVersion7(),
                DescriptionSubject.Of(branch.Id),
                branch.Version,
                language.Value,
                [.. missing.Select(one => one.Value)],
                texts
            )
        );

    /// <summary>
    /// Its name is not said, nor where it is: they may be of a person, and this goes to somebody else's machine.
    /// </summary>
    private async ValueTask<IReadOnlyList<TextToTranslate>> InContextAsync(
        Branch branch,
        TranslatedText written,
        CancellationToken cancellationToken
    )
    {
        var language = written.Language;
        var type = (await options.FindTypeAsync(branch.Type, cancellationToken))!;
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
