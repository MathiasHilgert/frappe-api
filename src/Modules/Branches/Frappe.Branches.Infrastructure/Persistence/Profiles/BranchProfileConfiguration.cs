using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Profiles;

internal sealed class BranchProfileConfiguration : IEntityTypeConfiguration<BranchProfile>
{
    public void Configure(EntityTypeBuilder<BranchProfile> builder)
    {
        builder.ToTable("branch_profiles");
        builder.HasKey(profile => profile.Id);
        builder
            .HasOne<Branch>()
            .WithOne()
            .HasForeignKey<BranchProfile>(profile => profile.Id)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(profile => profile.Facts);
        builder.Ignore(profile => profile.IsReached);
        builder.Property(profile => profile.Language).HasMaxLength(Locale.MaxLength);
        builder.Property(profile => profile.Website).HasMaxLength(Website.MaxLength);
        builder.Property(profile => profile.Instagram).HasMaxLength(InstagramUser.MaxLength);
        builder.Property(profile => profile.Facebook).HasMaxLength(FacebookUser.MaxLength);
        builder.Property(profile => profile.Tiktok).HasMaxLength(TikTokUser.MaxLength);
        builder.Property(profile => profile.X).HasMaxLength(XUser.MaxLength);
        builder.Ignore(profile => profile.Tags);
        builder.OwnsMany(profile => profile.ChosenTags, KeepTags);
        builder.Navigation(profile => profile.ChosenTags).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void KeepTags(OwnedNavigationBuilder<BranchProfile, BranchTag> tags)
    {
        // That no two are in the same place is a constraint PostgreSQL checks at the end of the transaction, since they
        // change places row by row. The model cannot say it: it is in the migration that creates the table.
        tags.ToTable("branch_tags", table => table.HasCheckConstraint("ck_branch_tags_position", "position >= 0"));
        tags.WithOwner().HasForeignKey("branch_id");
        tags.HasKey("branch_id", nameof(BranchTag.Code));
        tags.Property(tag => tag.Code).HasColumnName("tag").HasMaxLength(OptionCode.MaxLength);
        tags.HasOne<Tag>().WithMany().HasForeignKey(tag => tag.Code).OnDelete(DeleteBehavior.Restrict);
    }
}
