using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Profiles;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Frappe.Translations.Contracts;
using Frappe.Translations.Contracts.Commands;

namespace Frappe.Businesses.UnitTests.Fakes;

/// <summary>Who translates: it knows three languages, and keeps what it was asked.</summary>
internal sealed class FakeTranslations : ITranslationsFacade, ITextContext, IMessageSender
{
    private static readonly string[] Languages = ["es", "en", "fr"];

    public List<TranslateTextsV1> Asked { get; } = [];

    public LocalizedText TypeOfBusiness { get; } = FakeBusinessTypes.NameOf("type");

    /// <summary>What a handler asks through.</summary>
    public ProfileTranslator Translator => new(this, this, Types, this);

    public FakeBusinessTypes Types { get; } = new();

    public LocalizedText KindOf(ProfileText text) => FakeBusinessTypes.NameOf(text.ToString());

    public ValueTask<Result<IReadOnlyList<string>>> ListLanguagesAsync(
        string sourceLanguage,
        CancellationToken cancellationToken
    ) =>
        ValueTask.FromResult(
            Result.Of<IReadOnlyList<string>>([
                .. Languages.Where(language => !string.Equals(language, sourceLanguage, StringComparison.Ordinal)),
            ])
        );

    public ValueTask<Result<IReadOnlyList<LanguageTranslation>>> TranslateAsync(
        string sourceLanguage,
        IReadOnlyList<string>? targetLanguages,
        IReadOnlyList<TextToTranslate> texts,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public void Send<TMessage>(TMessage message, TimeSpan? expiresIn = null)
        where TMessage : class => Asked.Add((TranslateTextsV1)(object)message);

    public void SendTo<TMessage>(TenantId tenant, TMessage message)
        where TMessage : class => throw new NotSupportedException();
}
