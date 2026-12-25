using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Translations.Infrastructure.Persistence;

internal sealed class TranslationsDbContext(DbContextOptions<TranslationsDbContext> options)
    : ModuleDbContext(options, schema: "translations");
