using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Identity.Infrastructure.Persistence.Legal;

internal sealed class LegalDocumentConfiguration : IEntityTypeConfiguration<LegalDocument>
{
    /// <summary>At least one language, each under its tag and with something written: what a localized text is.</summary>
    private const string TextByLanguage = """
        jsonb_typeof(text) = 'object' AND text <> '{}' AND NOT jsonb_path_exists(text, 'strict $.keyvalue() ? (@.value.type() != "string" || !(@.value like_regex "\\S") || !(@.key like_regex "^(?=.{2,35}$)[A-Za-z]{2,3}((-[A-Za-z0-9]{1,8})*-[A-Za-z0-9]{2,8})?$"))')
        """;

    public void Configure(EntityTypeBuilder<LegalDocument> builder)
    {
        // The rows are written by hand, so the database refuses the ones the application could not read.
        builder.ToTable("legal_documents", table =>
        {
            table.HasCheckConstraint("ck_legal_documents_kind", "kind IN ('terms', 'privacy')");
            table.HasCheckConstraint("ck_legal_documents_version", "version ~ '^[0-9A-Za-z][0-9A-Za-z.-]*$'");
            table.HasCheckConstraint("ck_legal_documents_text", TextByLanguage);
        });
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(document => new { document.Kind, document.Version });
        builder.Property(document => document.Kind).HasMaxLength(16);
        builder.Property(document => document.Version).HasMaxLength(DocumentVersion.MaxLength);
    }
}
