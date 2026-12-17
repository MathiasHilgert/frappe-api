using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Platform.Persistence.Internal.KeyRing;

/// <summary>The one table of the Data Protection key ring. It belongs to no tenant and to no module.</summary>
internal sealed class KeyRingDbContext(DbContextOptions<KeyRingDbContext> options)
    : DbContext(options),
        IDataProtectionKeyContext
{
    /// <summary>What every host protects for: a value is only readable under the name it was protected with.</summary>
    public const string ApplicationName = "frappe";

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<DataProtectionKey>().ToTable(PlatformSchema.DataProtectionKeys, PlatformSchema.Name);
}
