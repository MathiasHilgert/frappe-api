using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Frappe.Businesses.Infrastructure.Persistence.Profiles;

internal sealed class ProfileConfiguration : IEntityTypeConfiguration<Profile>
{
    public void Configure(EntityTypeBuilder<Profile> builder)
    {
        builder.ToTable("profiles", table => table.HasCheckConstraint("ck_profiles_of_its_business", "id = tenant_id"));
        builder.HasKey(profile => profile.Id);
        builder.Property(profile => profile.Name).HasMaxLength(BusinessName.MaxLength);
        builder.Property(profile => profile.MainType).HasMaxLength(BusinessTypeCode.MaxLength);
        builder.Property(profile => profile.Language).HasMaxLength(Locale.MaxLength);
        builder
            .PrimitiveCollection(profile => profile.OtherTypes)
            .ElementType(type =>
                type.HasConversion(new ValueConverter<BusinessTypeCode, string>(code => code.Value, code => new(code)))
            );
        builder.HasOne<Business>().WithOne().HasForeignKey<Profile>(profile => profile.Id);
        builder.HasOne<BusinessType>().WithMany().HasForeignKey(profile => profile.MainType);
        builder.Property(profile => profile.Website).HasMaxLength(Website.MaxLength);
        builder.Property(profile => profile.Instagram).HasMaxLength(InstagramUser.MaxLength);
        builder.Property(profile => profile.Facebook).HasMaxLength(FacebookUser.MaxLength);
        builder.Property(profile => profile.Tiktok).HasMaxLength(TikTokUser.MaxLength);
        builder.Property(profile => profile.X).HasMaxLength(XUser.MaxLength);
    }
}
