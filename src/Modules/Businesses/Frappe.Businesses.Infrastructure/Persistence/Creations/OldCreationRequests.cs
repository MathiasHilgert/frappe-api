using Frappe.Businesses.Application.Ports;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Creations;

#pragma warning disable RS0030 // What is over deletes itself, by age: nobody did it, and nobody will ask who.
internal sealed class OldCreationRequests(BusinessesDbContext context) : IOldCreationRequests
{
    /// <summary>Nobody creates so many, and no transaction deletes more than this.</summary>
    private const int Batch = 10_000;

    public Task DeleteAsync(DateTimeOffset before, CancellationToken cancellationToken) =>
        context
            .CreationRequests.Where(request => request.CreatedAt < before)
            .OrderBy(request => request.CreatedAt)
            .Take(Batch)
            .ExecuteDeleteAsync(cancellationToken);
}
#pragma warning restore RS0030
