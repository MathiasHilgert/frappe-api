using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Frappe.Branches.Infrastructure.Persistence.Branches;

internal sealed class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    /// <summary>Folding takes the accents away, and a few characters come apart: into three, at most.</summary>
    private const int MaxFoldedLength = 3 * BranchName.MaxLength;

    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.ToTable("branches", table =>
        {
            table.HasCheckConstraint("ck_branches_offers", "launched_at IS NULL OR cardinality(offers) > 0");
            table.HasCheckConstraint(
                "ck_branches_reason",
                "(closing_reason IS NULL) = (closed_for_good_at IS NULL AND last_day IS NULL)"
            );
            table.HasCheckConstraint("ck_branches_launched", "launched_at IS NULL OR first_launched_at IS NOT NULL");
        });
        builder.HasKey(branch => branch.Id);
        builder.Ignore(branch => branch.Life);
        builder.Property(branch => branch.Name).HasMaxLength(BranchName.MaxLength);
        builder.Property(branch => branch.FoldedName).HasMaxLength(MaxFoldedLength);
        builder.Property(branch => branch.Type).HasMaxLength(OptionCode.MaxLength);
        builder.Property(branch => branch.Country).HasMaxLength(CountryCode.MaxLength);
        builder.Property(branch => branch.Locality).HasColumnName("locality_code").HasMaxLength(LocalityCode.MaxLength);
        builder.Property(branch => branch.Currency).HasMaxLength(CurrencyCode.MaxLength);
        builder.Property(branch => branch.Language).HasMaxLength(Locale.MaxLength);
        builder.Property(branch => branch.Neighbourhood).HasMaxLength(Neighbourhood.MaxLength);
        builder.Property(branch => branch.Website).HasMaxLength(Website.MaxLength);
        builder.Property(branch => branch.Instagram).HasMaxLength(InstagramUser.MaxLength);
        builder.Property(branch => branch.Facebook).HasMaxLength(FacebookUser.MaxLength);
        builder.Property(branch => branch.Tiktok).HasMaxLength(TikTokUser.MaxLength);
        builder.Property(branch => branch.X).HasMaxLength(XUser.MaxLength);
        builder.Property(branch => branch.ClosingReason).HasMaxLength(OptionCode.MaxLength);
        builder.PrimitiveCollection(branch => branch.Offers).HoldsServices();
        builder
            .PrimitiveCollection(branch => branch.Tags)
            .ElementType(tag =>
            {
                tag.HasConversion(new ValueConverter<TagCode, string>(code => code.Value, code => new(code)));
                tag.HasMaxLength(OptionCode.MaxLength);
            });

        builder.HasOne<BranchType>().WithMany().HasForeignKey(branch => branch.Type);
        builder.HasOne<ClosingReason>().WithMany().HasForeignKey(branch => branch.ClosingReason);

        // One closed for good leaves its name to another.
        builder
            .HasIndex(branch => branch.FoldedName)
            .IsUnique()
            .HasFilter("closed_for_good_at IS NULL")
            .HasDatabaseName(BranchesConstraints.UniqueName);

        // The few that somebody has to close when their day ends.
        builder
            .HasIndex(branch => branch.LastDay)
            .HasFilter("last_day IS NOT NULL AND closed_for_good_at IS NULL")
            .HasDatabaseName("ix_branches_last_day");
    }
}
