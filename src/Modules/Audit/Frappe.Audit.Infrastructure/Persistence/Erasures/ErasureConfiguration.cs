using Frappe.Audit.Domain.Erasures;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Audit.Infrastructure.Persistence.Erasures;

internal sealed class ErasureConfiguration : IEntityTypeConfiguration<Erasure>
{
    public void Configure(EntityTypeBuilder<Erasure> builder)
    {
        builder.ToTable("erasures");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(erasure => erasure.Id);
    }
}
