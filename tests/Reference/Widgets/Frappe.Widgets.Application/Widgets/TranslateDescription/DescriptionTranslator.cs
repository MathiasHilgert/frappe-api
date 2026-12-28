using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Domain;
using Frappe.Translations.Contracts;
using Frappe.Translations.Contracts.Commands;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.TranslateDescription;

/// <summary>Keeps what is asked for a description up to date with it. Every change of it calls this.</summary>
internal sealed class DescriptionTranslator(ITranslationsFacade translations, IMessageSender sender)
{
    /// <summary>What tells the descriptions from every other text of the platform.</summary>
    private const string Prefix = "widgets.widget.description:";

    /// <summary>The widget a text is the description of; none when it is another text.</summary>
    public static WidgetId? WidgetOf(string subject) =>
        subject.StartsWith(Prefix, StringComparison.Ordinal) && Guid.TryParse(subject.AsSpan(Prefix.Length), out var id)
            ? new WidgetId(id)
            : null;

    /// <summary>
    /// Asks for what the description lacks now, in place of what it asked for before. Nothing is asked when nothing
    /// changed: the version of the widget does not grow then, and the next change would come with the same one.
    /// </summary>
    public async ValueTask AskAsync(Widget widget, TranslatedText? before, CancellationToken cancellationToken)
    {
        if (widget.Description is not { } text || text == before)
            return;

        IReadOnlyList<Locale> missing = [];
        if (text.Mode == TranslationMode.Automatic)
        {
            var languages = await translations.ListLanguagesAsync(text.Language.Value, cancellationToken);
            missing = text.MissingFrom(languages.Value.Select(tag => Locale.Create(tag).Value));
        }

        // With no language it withdraws what may still wait, so that nobody pays for it, and says no text again.
        if (missing.Count == 0 && before?.Mode != TranslationMode.Automatic)
            return;

        sender.Send(
            new TranslateTextsV1(
                Guid.CreateVersion7(),
                $"{Prefix}{widget.Id.Value:D}",
                widget.Version,
                text.Language.Value,
                [.. missing.Select(language => language.Value)],
                missing.Count == 0 ? [] : [new DescriptionInContext(text, widget.Name).ToTranslate()]
            )
        );
    }
}
