using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Texts;

/// <summary>What a provider answered: every translation in the order of the texts, or why there is none.</summary>
internal sealed record ProviderAnswer
{
    private ProviderAnswer(IReadOnlyList<string> texts, FailureReason? failure)
    {
        Texts = texts;
        Failure = failure;
    }

    public IReadOnlyList<string> Texts { get; }

    public FailureReason? Failure { get; }

    public static ProviderAnswer Of(IReadOnlyList<string> texts) => new(texts, failure: null);

    public static ProviderAnswer Failed(FailureReason reason) => new([], reason);
}
