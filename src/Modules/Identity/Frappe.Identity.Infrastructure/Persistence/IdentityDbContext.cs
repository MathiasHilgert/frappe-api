using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Recoveries;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence;

internal sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options)
    : ModuleDbContext(options, schema: "identity")
{
    public DbSet<LegalDocument> LegalDocuments => Set<LegalDocument>();

    public DbSet<Subject> Subjects => Set<Subject>();

    public DbSet<Registration> Registrations => Set<Registration>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();

    public DbSet<EmailChange> EmailChanges => Set<EmailChange>();

    public DbSet<AccountRecovery> AccountRecoveries => Set<AccountRecovery>();
}
