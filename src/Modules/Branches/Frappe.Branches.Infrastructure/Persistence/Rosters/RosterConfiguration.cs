using Frappe.Branches.Domain.Rosters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Rosters;

internal sealed class RosterConfiguration : IEntityTypeConfiguration<Roster>
{
    public void Configure(EntityTypeBuilder<Roster> builder)
    {
        builder.ToTable("rosters", table =>
        {
            table.HasCheckConstraint("ck_rosters_of_its_business", "id = tenant_id");
            table.HasCheckConstraint(
                "ck_rosters_raised",
                $"raised_to BETWEEN {Roster.Default + 1} AND {Roster.Highest}"
            );
        });
        builder.HasKey(roster => roster.Id);
    }
}
