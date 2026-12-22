using Frappe.Identity.Domain.PasswordResets;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Identity.Infrastructure.Persistence.PasswordResets;

internal sealed class PasswordResetConfiguration : IEntityTypeConfiguration<PasswordReset>
{
    public void Configure(EntityTypeBuilder<PasswordReset> builder)
    {
        builder.ToTable("password_resets");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(reset => reset.Id);
        builder.HasPersonalLookup(reset => reset.Email);
        builder.OwnsOne(reset => reset.Code, code => code.HasIndex(one => one.SentAt));
        builder.Navigation(reset => reset.Code).IsRequired();
    }
}
