using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Identity.Infrastructure.Persistence.Subjects;

internal sealed class SubjectConfiguration : IEntityTypeConfiguration<Subject>
{
    public void Configure(EntityTypeBuilder<Subject> builder)
    {
        builder.ToTable("subjects");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(subject => subject.Id);
        builder.HasIndex(subject => subject.LinkId).IsUnique().IsCreatedConcurrently();
        builder.OwnsOne(
            subject => subject.Account,
            account =>
            {
                account.ToTable("accounts");
                account.HasPersonalLookup(one => one.Email, isUnique: true);
                account.Property(one => one.Locale).HasMaxLength(Locale.MaxLength);
            }
        );
        builder.OwnsOne(
            subject => subject.Password,
            password =>
            {
                password.ToTable("passwords");
                password.Property(one => one.Hash).HasMaxLength(PasswordHash.MaxLength);
            }
        );
        builder.OwnsMany(
            subject => subject.Acceptances,
            acceptance =>
            {
                acceptance.ToTable("legal_acceptances");
                acceptance.WithOwner().HasForeignKey("SubjectId");
                acceptance.HasKey("SubjectId", nameof(LegalAcceptance.Kind), nameof(LegalAcceptance.Version));
                acceptance.Property(one => one.Kind).HasMaxLength(16);
                acceptance.Property(one => one.Version).HasMaxLength(DocumentVersion.MaxLength);
            }
        );
        builder.Navigation(subject => subject.Acceptances).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
