using Frappe.Platform.Persistence;
using Frappe.Widgets.Domain.Technicians;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Widgets.Infrastructure.Persistence.Technicians;

internal sealed class TechnicianConfiguration : IEntityTypeConfiguration<Technician>
{
    public void Configure(EntityTypeBuilder<Technician> builder)
    {
        builder.ToTable("technicians");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(technician => technician.Id);
        builder.HasPersonalLookup(technician => technician.Email, isUnique: true);
        builder.OwnsOne(
            technician => technician.Backup,
            backup =>
            {
                backup.ToTable("technician_backups");
                backup.HasPersonalLookup(one => one.Email, isUnique: true);
            }
        );
    }
}
