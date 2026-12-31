using Frappe.Branches.Domain.Options;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Branches.Infrastructure.Persistence.Options;

internal sealed class DayMomentConfiguration : IEntityTypeConfiguration<DayMoment>
{
    public void Configure(EntityTypeBuilder<DayMoment> builder)
    {
        builder.ToTable("day_moments");
        builder.IsGlobal(GlobalAccess.ReadOnly);
        builder.HasKey(moment => moment.Id);
        builder.Property(moment => moment.Id).HasMaxLength(OptionCode.MaxLength);
    }
}
