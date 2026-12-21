using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Identity.Infrastructure.Persistence.Legal;

internal sealed class LegalDocumentConfiguration : IEntityTypeConfiguration<LegalDocument>
{
    public void Configure(EntityTypeBuilder<LegalDocument> builder)
    {
        // The rows are written by hand, so the database refuses the ones the application could not read.
        builder.ToTable("legal_documents", table =>
        {
            table.HasCheckConstraint("ck_legal_documents_kind", "kind IN ('terms', 'privacy')");
            table.HasCheckConstraint("ck_legal_documents_version", "version ~ '^[0-9A-Za-z.-]+$'");
            table.HasCheckConstraint(
                "ck_legal_documents_text",
                "jsonb_typeof(text) = 'object' AND length(coalesce(text ->> 'en', '')) > 0"
            );
        });
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(document => new { document.Kind, document.Version });
        builder.Property(document => document.Kind).HasMaxLength(16);
        builder.Property(document => document.Version).HasMaxLength(DocumentVersion.MaxLength);
    }
}
