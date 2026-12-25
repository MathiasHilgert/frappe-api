using Frappe.Translations.Application.Ports;
using Frappe.Translations.Domain.Requests;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Translations.Infrastructure.Persistence.Requests;

internal sealed class TranslationRequestRepository(TranslationsDbContext context) : ITranslationRequestRepository
{
    public Task<TranslationRequest?> GetAsync(TranslationRequestId id, CancellationToken cancellationToken) =>
        context.Requests.FirstOrDefaultAsync(request => request.Id == id, cancellationToken);

    public Task<TranslationRequest?> FindAsync(RequestSubject subject, CancellationToken cancellationToken) =>
        context.Requests.FirstOrDefaultAsync(request => request.Subject == subject, cancellationToken);

    public async Task<IReadOnlyList<TranslationRequest>> ListDueBeforeAsync(
        DateTimeOffset moment,
        int limit,
        CancellationToken cancellationToken
    ) =>
        await context
            .Requests.Where(request => request.DueAt < moment)
            .OrderBy(request => request.DueAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public void Add(TranslationRequest request) => context.Requests.Add(request);

    public void Remove(TranslationRequest request) => context.Requests.Remove(request);
}
