using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Identity.Infrastructure.Persistence.Sessions;

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("sessions");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(session => session.Id);
        builder.Property(session => session.Method).HasMaxLength(16);
        builder.HasIndex(session => session.TokenHash).IsUnique();
        builder.HasOne<Subject>().WithMany().HasForeignKey(session => session.SubjectId);
    }
}
