using Frappe.Translations.Domain.Requests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Translations.Infrastructure.Persistence.Requests;

internal sealed class TranslationRequestConfiguration : IEntityTypeConfiguration<TranslationRequest>
{
    public void Configure(EntityTypeBuilder<TranslationRequest> builder)
    {
        builder.ToTable("requests");
        builder.HasKey(request => request.Id);
        builder.Property(request => request.Subject).HasMaxLength(RequestSubject.MaxLength);
        builder.Property(request => request.Batch).HasColumnName("texts");
        builder.OwnsMany(
            request => request.Languages,
            languages =>
            {
                languages.ToTable("request_languages");
                languages.WithOwner().HasForeignKey("request_id");
                languages.HasKey("request_id", nameof(RequestedLanguage.Language));
            }
        );
        builder.Navigation(request => request.Languages).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(request => request.DueAt);
        builder
            .HasIndex(request => request.Subject)
            .IsUnique()
            .HasDatabaseName(TranslationsConstraints.OneRequestPerSubject);
    }
}
