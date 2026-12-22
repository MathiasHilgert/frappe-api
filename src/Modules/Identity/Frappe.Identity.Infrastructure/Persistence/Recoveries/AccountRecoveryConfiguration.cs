using Frappe.Identity.Domain.Recoveries;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Identity.Infrastructure.Persistence.Recoveries;

internal sealed class AccountRecoveryConfiguration : IEntityTypeConfiguration<AccountRecovery>
{
    // It points to nothing: it is the record of what was done, and stays when the rest is gone.
    public void Configure(EntityTypeBuilder<AccountRecovery> builder)
    {
        builder.ToTable("account_recoveries");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(recovery => recovery.Id);
        builder.HasIndex(recovery => recovery.EmailChangeId).IsUnique();
    }
}
