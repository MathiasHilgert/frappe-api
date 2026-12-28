using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.IntegrationTests;

/// <summary>Never asks anybody to wait: a test does in a second what a person does in days. The real one has its own tests.</summary>
internal sealed class PatientAllowance : IInvitationAllowance
{
    public Task<TimeSpan?> TakeAsync(PersonId by, InvitedEmail email, CancellationToken cancellationToken) =>
        Task.FromResult<TimeSpan?>(null);
}
