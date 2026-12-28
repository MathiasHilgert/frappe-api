using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Businesses.Infrastructure.Persistence.Profiles;

/// <summary>In a table of its own: whoever reads a profile does not carry a picture that only the mails use.</summary>
internal sealed class MailLogoConfiguration : IEntityTypeConfiguration<MailLogo>
{
    public void Configure(EntityTypeBuilder<MailLogo> builder)
    {
        builder.ToTable("mail_logos", table =>
            table.HasCheckConstraint("ck_mail_logos_of_its_business", "business_id = tenant_id")
        );
        builder.HasKey(logo => logo.BusinessId);
        builder.HasOne<Business>().WithOne().HasForeignKey<MailLogo>(logo => logo.BusinessId);
    }
}
