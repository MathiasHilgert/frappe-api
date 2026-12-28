using Frappe.Platform.Persistence.Internal.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata.Conventions;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>In which order a tenant leaves the tables of a module.</summary>
public sealed class TenantPartsTests
{
    [Test]
    public async Task TableThatPointsToAnother_IsEmptiedBefore()
    {
        var order = TenantParts.InOrder(
            ModelOf(builder =>
            {
                builder.Entity<Leaf>().HasOne<Branch>().WithMany().HasForeignKey(leaf => leaf.OtherId);
                builder.Entity<Branch>().HasOne<Trunk>().WithMany().HasForeignKey(branch => branch.OtherId);
                builder.Entity<Trunk>().HasOne<Trunk>().WithMany().HasForeignKey(trunk => trunk.OtherId);
            })
        );

        await Assert.That(string.Join(',', order)).IsEqualTo("Leaf,Branch,Trunk");
    }

    /// <summary>What names no tenant is of everybody, and nobody empties it.</summary>
    [Test]
    public async Task TableOfNoTenant_IsLeft()
    {
        var order = TenantParts.InOrder(
            ModelOf(builder =>
            {
                builder.Entity<Leaf>();
                builder.Entity<Nobodys>();
            })
        );

        await Assert.That(string.Join(',', order)).IsEqualTo("Leaf");
    }

    [Test]
    public async Task TablesThatPointToEachOther_AreRefused()
    {
        var model = ModelOf(builder =>
        {
            builder.Entity<Leaf>().HasOne<Branch>().WithMany().HasForeignKey(leaf => leaf.OtherId);
            builder.Entity<Branch>().HasOne<Leaf>().WithMany().HasForeignKey(branch => branch.OtherId);
        });

        await Assert
            .That(() => TenantParts.InOrder(model))
            .Throws<InvalidOperationException>()
            .WithMessageContaining("Leaf", StringComparison.Ordinal);
    }

    private static IModel ModelOf(Action<ModelBuilder> build)
    {
        var builder = NpgsqlConventionSetBuilder.CreateModelBuilder();
        build(builder);
        return builder.FinalizeModel();
    }

    private sealed class Leaf
    {
        public int Id { get; set; }

        public int? OtherId { get; set; }

        public Guid TenantId { get; set; }
    }

    private sealed class Branch
    {
        public int Id { get; set; }

        public int? OtherId { get; set; }

        public Guid TenantId { get; set; }
    }

    private sealed class Trunk
    {
        public int Id { get; set; }

        public int? OtherId { get; set; }

        public Guid TenantId { get; set; }
    }

    private sealed class Nobodys
    {
        public int Id { get; set; }
    }
}
