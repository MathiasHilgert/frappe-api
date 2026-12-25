using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application.Texts;

/// <summary>What a provider answered: every translation in the order of the texts, or why there is none.</summary>
internal sealed record ProviderAnswer
{
    private ProviderAnswer(IReadOnlyList<string> texts, FailureReason? failure, TimeSpan? retryAfter)
    {
        Texts = texts;
        Failure = failure;
        RetryAfter = retryAfter;
    }

    public IReadOnlyList<string> Texts { get; }

    public FailureReason? Failure { get; }

    /// <summary>How long it asked to wait before the next call, when it said it.</summary>
    public TimeSpan? RetryAfter { get; }

    public static ProviderAnswer Of(IReadOnlyList<string> texts) => new(texts, failure: null, retryAfter: null);

    public static ProviderAnswer Failed(FailureReason reason, TimeSpan? retryAfter = null) =>
        new([], reason, retryAfter);
}
