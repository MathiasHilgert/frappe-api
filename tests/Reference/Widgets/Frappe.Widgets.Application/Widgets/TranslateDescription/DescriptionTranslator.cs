using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Domain;
using Frappe.Translations.Contracts;
using Frappe.Translations.Contracts.Commands;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.TranslateDescription;

/// <summary>Asks for what a description lacks, when it is translated on its own. Every change of it calls this.</summary>
internal sealed class DescriptionTranslator(ITranslationsFacade translations, IMessageSender sender)
{
    /// <summary>What tells the descriptions from every other text of the platform.</summary>
    private const string Prefix = "widgets.widget.description:";

    /// <summary>The widget a text is the description of; none when it is another text.</summary>
    public static WidgetId? WidgetOf(string subject) =>
        subject.StartsWith(Prefix, StringComparison.Ordinal) && Guid.TryParse(subject.AsSpan(Prefix.Length), out var id)
            ? new WidgetId(id)
            : null;

    public async ValueTask AskAsync(Widget widget, CancellationToken cancellationToken)
    {
        if (widget.Description is not { Mode: TranslationMode.Automatic } text)
            return;

        var languages = await translations.ListLanguagesAsync(text.Language.Value, cancellationToken);
        var missing = text.MissingFrom(languages.Value.Select(tag => Locale.Create(tag).Value));
        if (missing.Count == 0)
            return;

        // The version grows with each change that is kept, and that is all a revision has to do.
        sender.Send(
            new TranslateTextsV1(
                Guid.CreateVersion7(),
                $"{Prefix}{widget.Id.Value:D}",
                widget.Version,
                text.Language.Value,
                [.. missing.Select(language => language.Value)],
                [new DescriptionInContext(text, widget.Name).ToTranslate()]
            )
        );
    }
}
