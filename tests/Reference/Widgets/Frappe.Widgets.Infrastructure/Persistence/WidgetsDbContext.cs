using Frappe.Platform.Persistence;
using Frappe.Widgets.Domain.Calibrations;
using Frappe.Widgets.Domain.Ledger;
using Frappe.Widgets.Domain.Materials;
using Frappe.Widgets.Domain.Technicians;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence;

internal sealed class WidgetsDbContext(DbContextOptions<WidgetsDbContext> options)
    : ModuleDbContext(options, schema: "widgets")
{
    public DbSet<Widget> Widgets => Set<Widget>();

    public DbSet<Calibration> Calibrations => Set<Calibration>();

    public DbSet<LedgerEntry> Ledger => Set<LedgerEntry>();

    public DbSet<Material> Materials => Set<Material>();

    public DbSet<MaterialPrice> MaterialPrices => Set<MaterialPrice>();

    public DbSet<Technician> Technicians => Set<Technician>();
}
