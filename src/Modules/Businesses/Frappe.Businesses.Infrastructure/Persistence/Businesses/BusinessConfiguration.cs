using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Businesses.Infrastructure.Persistence.Businesses;

internal sealed class BusinessConfiguration : IEntityTypeConfiguration<Business>
{
    /// <summary>A business stops having a primary owner only when nothing is kept of it.</summary>
    private const string OwnedUntilErased = "(primary_owner_id IS NULL) = (erased_at IS NOT NULL)";

    public void Configure(EntityTypeBuilder<Business> builder)
    {
        builder.ToTable("businesses", table =>
        {
            table.HasCheckConstraint("ck_businesses_primary_owner", OwnedUntilErased);
            table.HasCheckConstraint("ck_businesses_closing", "(closed_at IS NULL) = (closes_on IS NULL)");
        });
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(business => business.Id);
        builder.Ignore(business => business.Life);
        builder.HasIndex(business => business.PrimaryOwnerId).HasFilter("archived_at IS NULL AND erased_at IS NULL");
        builder.OwnsMany(
            business => business.Owners,
            owner =>
            {
                // That the primary owner is one of these is a key PostgreSQL checks at the end of the transaction, which
                // the model cannot say. It is in the migration that creates the tables.
                owner.ToTable("owners");
                owner.WithOwner().HasForeignKey("BusinessId");
                owner.HasKey("BusinessId", nameof(Owner.PersonId));
                owner.HasIndex(one => one.PersonId);
            }
        );
        builder.Navigation(business => business.Owners).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
