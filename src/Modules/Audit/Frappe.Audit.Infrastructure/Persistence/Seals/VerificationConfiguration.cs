using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Audit.Infrastructure.Persistence.Seals;

internal sealed class VerificationConfiguration : IEntityTypeConfiguration<Verification>
{
    public void Configure(EntityTypeBuilder<Verification> builder)
    {
        builder.ToTable("verifications");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(verification => verification.Id);
        builder
            .Property(verification => verification.StillBroken)
            .HasConversion(
                numbers => numbers.Select(number => number.Value).ToArray(),
                values => values.Select(value => new SealNumber(value)).ToArray(),
                // It is written once and never changed.
                new ValueComparer<IReadOnlyList<SealNumber>>(
                    (one, other) => ReferenceEquals(one, other),
                    numbers => numbers.Count,
                    numbers => numbers
                )
            );
    }
}
