using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Identity.Infrastructure.Persistence.Registrations;

internal sealed class RegistrationConfiguration : IEntityTypeConfiguration<Registration>
{
    public void Configure(EntityTypeBuilder<Registration> builder)
    {
        builder.ToTable("registrations");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(registration => registration.Id);
        builder.Property(registration => registration.PasswordHash).HasMaxLength(PasswordHash.MaxLength);
        builder.Property(registration => registration.Locale).HasMaxLength(Locale.MaxLength);
        builder.Property(registration => registration.Terms).HasMaxLength(DocumentVersion.MaxLength);
        builder.Property(registration => registration.Privacy).HasMaxLength(DocumentVersion.MaxLength);
        builder.OwnsOne(registration => registration.Code, code => code.HasIndex(one => one.SentAt));
        builder.Navigation(registration => registration.Code).IsRequired();
    }
}
