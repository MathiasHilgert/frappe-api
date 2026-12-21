using Frappe.Identity.Domain.Legal;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Legal;

internal static class PublishedDocuments
{
    /// <summary>
    /// What is published at that moment, the version in force first. Two published at once are told apart by their
    /// name, so everybody is asked for the same one.
    /// </summary>
    public static IQueryable<LegalDocument> PublishedAt(this IQueryable<LegalDocument> documents, DateTimeOffset now) =>
        documents
            .AsNoTracking()
            .Where(document => document.PublishedAt <= now)
            .OrderByDescending(document => document.PublishedAt)
            .ThenByDescending(document => document.Version);
}
