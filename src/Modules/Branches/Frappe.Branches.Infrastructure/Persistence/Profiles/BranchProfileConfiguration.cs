using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Contacts;
using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Profiles;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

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
        builder
            .PrimitiveCollection(profile => profile.Tags)
            .ElementType(tag =>
            {
                tag.HasConversion(new ValueConverter<TagCode, string>(code => code.Value, code => new(code)));
                tag.HasMaxLength(OptionCode.MaxLength);
            });
    }
}
