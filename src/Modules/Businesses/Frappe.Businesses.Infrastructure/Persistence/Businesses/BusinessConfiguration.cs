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
            table.HasCheckConstraint(
                "ck_businesses_suspension",
                "(suspended_at IS NULL) = (suspension_reason IS NULL)"
            );
            table.HasCheckConstraint(
                "ck_businesses_transfer_offer",
                "(transfer_offered_to IS NULL) = (transfer_offer_expires_at IS NULL)"
            );
            table.HasCheckConstraint(
                "ck_businesses_transfer_offer_id",
                "(transfer_offer_id IS NULL) = (transfer_offered_to IS NULL)"
            );
        });
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(business => business.Id);
        builder.Ignore(business => business.Life);

        // Not an owned type: read with the business held, EF Core would join the table to itself, and that second copy is the
        // one there was before the wait.
        builder.Ignore(business => business.TransferOffer);
        builder
            .HasIndex(business => business.TransferOfferExpiresAt)
            .HasFilter("transfer_offer_expires_at IS NOT NULL")
            .IsCreatedConcurrently();
        builder
            .HasIndex(business => business.ClosesOn)
            .HasFilter("closes_on IS NOT NULL AND archived_at IS NULL AND erased_at IS NULL")
            .IsCreatedConcurrently();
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
        ConfigureInvitations(builder);
    }

    private static void ConfigureInvitations(EntityTypeBuilder<Business> builder)
    {
        builder.OwnsMany(
            business => business.Invitations,
            invitation =>
            {
                // That a business has one open invitation for each address is an index over the hash of the address, which
                // the platform adds after this. It is in the migration that creates the table.
                invitation.ToTable("owner_invitations");
                invitation.WithOwner().HasForeignKey("BusinessId");
                invitation.HasKey(one => one.Id);
                invitation.HasPersonalLookup(one => one.Email);

                // What the job looks for, which is a few among all of them.
                invitation.HasIndex(one => one.ExpiresAt).HasFilter("ended_at IS NULL");
                invitation.HasIndex(one => one.RefusedAt).HasFilter("refused_at IS NOT NULL AND ended_at IS NULL");
                invitation.HasIndex(one => one.EndedAt).HasFilter("ended_at IS NOT NULL");
            }
        );
        builder.Navigation(business => business.Invitations).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
