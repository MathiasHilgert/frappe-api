using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Audit.Infrastructure.Persistence;

internal sealed class AuditDbContext(DbContextOptions<AuditDbContext> options)
    : ModuleDbContext(options, schema: "audit");
