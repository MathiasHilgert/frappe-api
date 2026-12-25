using Frappe.Translations.Domain.Requests;

namespace Frappe.Translations.Application.Ports;

internal interface ITranslationRequestRepository
{
    Task<TranslationRequest?> GetAsync(TranslationRequestId id, CancellationToken cancellationToken);

    /// <summary>The request that waits for a subject.</summary>
    Task<TranslationRequest?> FindAsync(RequestSubject subject, CancellationToken cancellationToken);

    /// <summary>The requests that were due before a moment, the oldest first.</summary>
    Task<IReadOnlyList<TranslationRequest>> ListDueBeforeAsync(
        DateTimeOffset moment,
        int limit,
        CancellationToken cancellationToken
    );

    void Add(TranslationRequest request);

    void Remove(TranslationRequest request);
}
