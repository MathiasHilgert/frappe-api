using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Creations;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Businesses.Infrastructure.Persistence.Creations;

internal sealed class CreationRequestConfiguration : IEntityTypeConfiguration<CreationRequest>
{
    public void Configure(EntityTypeBuilder<CreationRequest> builder)
    {
        builder.ToTable("creation_requests");
        builder.IsGlobal(GlobalAccess.Private);
        builder.HasKey(request => new { request.PersonId, request.Key });
        builder.Property(request => request.Key).HasMaxLength(CreationRequest.MaxKeyLength);
        builder.Property(request => request.RequestHash).HasMaxLength(64);
        builder.HasIndex(request => request.CreatedAt);
        builder.HasOne<Business>().WithMany().HasForeignKey(request => request.BusinessId);
    }
}
