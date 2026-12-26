using Frappe.Platform.Persistence;
using Frappe.Translations.Domain.Requests;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Translations.Infrastructure.Persistence;

internal sealed class TranslationsDbContext(DbContextOptions<TranslationsDbContext> options)
    : ModuleDbContext(options, schema: "translations")
{
    public DbSet<TranslationRequest> Requests => Set<TranslationRequest>();
}
