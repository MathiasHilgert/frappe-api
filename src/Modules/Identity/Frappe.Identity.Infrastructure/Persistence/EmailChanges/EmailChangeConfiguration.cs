using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Identity.Infrastructure.Persistence.EmailChanges;

internal sealed class EmailChangeConfiguration : IEntityTypeConfiguration<EmailChange>
{
    public void Configure(EntityTypeBuilder<EmailChange> builder)
    {
        builder.ToTable("email_changes");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(change => change.Id);
        builder.HasPersonalLookup(change => change.PreviousEmail);
        builder.OwnsOne(change => change.Code);
        builder.Navigation(change => change.Code).IsRequired();
        builder.HasOne<Subject>().WithMany().HasForeignKey(change => change.SubjectId);
    }
}
