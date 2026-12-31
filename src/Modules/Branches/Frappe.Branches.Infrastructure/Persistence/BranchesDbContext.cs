using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Branches.Infrastructure.Persistence;

internal sealed class BranchesDbContext(DbContextOptions<BranchesDbContext> options)
    : ModuleDbContext(options, schema: "branches");
