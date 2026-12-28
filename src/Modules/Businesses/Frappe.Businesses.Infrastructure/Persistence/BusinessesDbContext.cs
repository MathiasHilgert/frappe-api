using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Creations;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence;

internal sealed class BusinessesDbContext(DbContextOptions<BusinessesDbContext> options)
    : ModuleDbContext(options, schema: "businesses")
{
    public DbSet<Business> Businesses => Set<Business>();

    public DbSet<OwnershipTransfer> OwnershipTransfers => Set<OwnershipTransfer>();

    public DbSet<Profile> Profiles => Set<Profile>();

    public DbSet<BusinessCard> Cards => Set<BusinessCard>();

    public DbSet<MailLogo> MailLogos => Set<MailLogo>();

    public DbSet<BusinessType> Types => Set<BusinessType>();

    public DbSet<CreationLimit> CreationLimits => Set<CreationLimit>();

    public DbSet<CreationRequest> CreationRequests => Set<CreationRequest>();
}
