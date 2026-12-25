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

    public void Add(TranslationRequest request) => context.Requests.Add(request);

    public void Remove(TranslationRequest request) => context.Requests.Remove(request);
}
