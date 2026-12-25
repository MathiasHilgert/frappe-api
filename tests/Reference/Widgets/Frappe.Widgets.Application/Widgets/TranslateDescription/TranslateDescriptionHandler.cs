using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Translations.Contracts;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Application.Widgets.GetDescription;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.TranslateDescription;

/// <summary>
/// Read, translate, keep: two short units of work with the call between them. Nobody holds the widget meanwhile, so
/// somebody may change it: what no longer applies is left out when it is kept.
/// </summary>
[ExternalEffect]
internal sealed class TranslateDescriptionHandler(
    IUnitOfWorkScope unitOfWork,
    IWidgetRepository widgets,
    ITranslationsFacade translations,
    ICommandHandler<AcceptTranslations, Result<TranslatedText>> accept
) : ICommandHandler<TranslateDescription, Result<TranslatedDescription>>
{
    public async ValueTask<Result<TranslatedDescription>> Handle(
        TranslateDescription command,
        CancellationToken cancellationToken
    )
    {
        var read = await unitOfWork.RunAsync(
            token => ReadAsync(command.WidgetId, token),
            writesInbox: false,
            cancellationToken
        );
        if (read.IsFailure)
            return read.Error;

        var (text, _) = read.Value;
        var languages = await translations.ListLanguagesAsync(text.Language.Value, cancellationToken);
        if (languages.IsFailure)
            return languages.Error;

        // Only what is missing: the rest is there, and a person's is never replaced.
        var missing = text.MissingFrom(languages.Value.Select(tag => Locale.Create(tag).Value));
        if (missing.Count == 0)
            return Seen(text, []);

        var translated = await translations.TranslateAsync(
            text.Language.Value,
            [.. missing.Select(language => language.Value)],
            [read.Value.ToTranslate()],
            cancellationToken
        );
        if (translated.IsFailure)
            return translated.Error;

        MachineTranslation[] made =
        [
            .. from language in translated.Value
            from item in language.Texts
            select new MachineTranslation(Locale.Create(language.Language).Value, item.Text, item.SourceFingerprint),
        ];
        TranslatedDescription.FailedLanguage[] failed =
        [
            .. from language in translated.Value
            let reason = language.Failure
            where reason is not null
            select new TranslatedDescription.FailedLanguage(language.Language, reason),
        ];
        if (made.Length == 0)
            return Seen(text, failed);

        var kept = await unitOfWork.RunAsync(
            token => accept.Handle(new(command.WidgetId, made), token),
            writesInbox: false,
            cancellationToken
        );
        return kept.IsFailure ? kept.Error : Seen(kept.Value, failed);
    }

    private static TranslatedDescription Seen(
        TranslatedText text,
        IReadOnlyList<TranslatedDescription.FailedLanguage> failed
    ) => new(text.Language.Value, text.Original.Value, DescriptionResponse.TranslationsOf(text), failed);

    private async ValueTask<Result<DescriptionInContext>> ReadAsync(WidgetId id, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(id, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(id);

        var description = widget.DescriptionToTranslate();
        return description.IsFailure ? description.Error : new DescriptionInContext(description.Value, widget.Name);
    }
}
