using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Localities;

internal sealed class LocalityConfiguration : IEntityTypeConfiguration<Locality>
{
    public void Configure(EntityTypeBuilder<Locality> builder)
    {
        builder.ToTable("localities");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(locality => locality.Id);
        builder.Ignore(locality => locality.Centre);
        builder.Property(locality => locality.Id).HasMaxLength(40);
        builder.Property(locality => locality.Country).HasMaxLength(2);
        builder.Property(locality => locality.Name).HasMaxLength(200);
        builder.Property(locality => locality.SearchName).HasMaxLength(200);
        builder.Property(locality => locality.Division).HasMaxLength(40);
        builder.Property(locality => locality.Government).HasMaxLength(40);
        builder.Property(locality => locality.TimeZone).HasMaxLength(64);
        builder.Property(locality => locality.PartOf).HasMaxLength(40);
        builder
            .HasOne<Country>()
            .WithMany()
            .HasForeignKey(locality => locality.Country)
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<Division>()
            .WithMany()
            .HasForeignKey(locality => new { locality.Division, locality.Country })
            .HasPrincipalKey(division => new { division.Id, division.Country })
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<Division>()
            .WithMany()
            .HasForeignKey(locality => new { locality.Government, locality.Country })
            .HasPrincipalKey(division => new { division.Id, division.Country })
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne<Locality>()
            .WithMany()
            .HasForeignKey(locality => new { locality.PartOf, locality.Country })
            .HasPrincipalKey(locality => new { locality.Id, locality.Country })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(locality => new { locality.Division, locality.Country }).IsCreatedConcurrently();
        builder.HasIndex(locality => new { locality.Government, locality.Country }).IsCreatedConcurrently();
        builder.HasIndex(locality => new { locality.PartOf, locality.Country }).IsCreatedConcurrently();

        // A list is one country in name order; the code breaks ties.
        builder.HasIndex(locality => new
        {
            locality.Country,
            locality.Name,
            locality.Id,
        });
    }
}
