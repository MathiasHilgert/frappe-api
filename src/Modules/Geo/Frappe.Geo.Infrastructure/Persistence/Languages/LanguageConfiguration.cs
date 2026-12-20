using Frappe.Geo.Domain.Languages;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Geo.Infrastructure.Persistence.Languages;

internal sealed class LanguageConfiguration : IEntityTypeConfiguration<Language>
{
    public void Configure(EntityTypeBuilder<Language> builder)
    {
        builder.ToTable("languages");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(language => language.Id);
        builder.Property(language => language.Id).HasMaxLength(35);
        builder.Property(language => language.OwnName).HasMaxLength(100);
        builder.Property(language => language.Direction).HasConversion<string>().HasMaxLength(16);
    }
}
