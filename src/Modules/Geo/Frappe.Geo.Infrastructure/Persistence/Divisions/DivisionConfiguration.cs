using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Divisions;

internal sealed class DivisionConfiguration : IEntityTypeConfiguration<Division>
{
    public void Configure(EntityTypeBuilder<Division> builder)
    {
        builder.ToTable("divisions");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(division => division.Id);
        builder.Property(division => division.Id).HasMaxLength(40);
        builder.Property(division => division.Country).HasMaxLength(2);
        builder.Property(division => division.Kind).HasMaxLength(40);
        builder.Property(division => division.Name).HasMaxLength(200);
        builder.Property(division => division.SearchName).HasMaxLength(200);
        builder.Property(division => division.Parent).HasMaxLength(40);
        builder.Property(division => division.TimeZone).HasMaxLength(64);
        builder
            .HasOne<DivisionKind>()
            .WithMany()
            .HasForeignKey(division => new { division.Country, division.Kind })
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<Division>()
            .WithMany()
            .HasForeignKey(division => new { division.Parent, division.Country })
            .HasPrincipalKey(division => new { division.Id, division.Country })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(division => new { division.Parent, division.Country }).IsCreatedConcurrently();

        // A list is one country, often one level, in name order; the code breaks ties.
        builder.HasIndex(division => new
        {
            division.Country,
            division.Kind,
            division.Name,
            division.Id,
        });
    }
}
