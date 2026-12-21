using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence;

internal sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options)
    : ModuleDbContext(options, schema: "identity")
{
    public DbSet<LegalDocument> LegalDocuments => Set<LegalDocument>();
}
