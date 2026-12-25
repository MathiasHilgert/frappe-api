using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Translations.Application.Ports;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Texts.TranslateNow;

[ExternalEffect]
internal sealed class TranslateNowHandler(
    TranslationDesk desk,
    ITranslationProvider provider,
    TranslationSettings settings
) : ICommandHandler<TranslateNow, Result<Translated>>
{
    public async ValueTask<Result<Translated>> Handle(TranslateNow command, CancellationToken cancellationToken)
    {
        var languages = command.Languages ?? TargetLanguages.Of(command.Batch.Language, provider.Languages);
        return new Translated(
            await desk.TranslateAsync(
                command.Asker,
                Haste.Now,
                command.Batch,
                languages,
                settings.Patience,
                cancellationToken
            )
        );
    }
}
