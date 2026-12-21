using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.IntegrationTests;

/// <summary>
/// The real count of codes, except for an address that starts with <see cref="Prefix"/>: its tests move the clock of a
/// registration back, and nobody can move the clock of the store.
/// </summary>
internal sealed class PatientAllowance(ICodeAllowance real) : ICodeAllowance
{
    public const string Prefix = "patient-";

    public Task<TimeSpan?> TakeAsync(Email address, CancellationToken cancellationToken) =>
        address.Value.StartsWith(Prefix, StringComparison.Ordinal)
            ? Task.FromResult<TimeSpan?>(null)
            : real.TakeAsync(address, cancellationToken);
}
