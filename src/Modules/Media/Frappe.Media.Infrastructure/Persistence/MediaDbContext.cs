using Frappe.Media.Domain.Galleries;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Media.Infrastructure.Persistence;

internal sealed class MediaDbContext(DbContextOptions<MediaDbContext> options)
    : ModuleDbContext(options, schema: "media")
{
    public DbSet<Picture> Pictures => Set<Picture>();

    public DbSet<Gallery> Galleries => Set<Gallery>();
}
