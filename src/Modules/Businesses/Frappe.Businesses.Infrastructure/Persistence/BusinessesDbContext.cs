using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence;

internal sealed class BusinessesDbContext(DbContextOptions<BusinessesDbContext> options)
    : ModuleDbContext(options, schema: "businesses");
