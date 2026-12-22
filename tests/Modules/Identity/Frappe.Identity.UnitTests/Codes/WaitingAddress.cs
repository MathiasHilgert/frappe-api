using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.UnitTests.Codes;

/// <summary>Whether an address waits for its wrong codes. Asking counts nothing.</summary>
internal sealed class WaitingAddress(bool waits) : ICodeFailures
{
    public Task<TimeSpan?> WaitAsync(Email address, CancellationToken cancellationToken) =>
        Task.FromResult<TimeSpan?>(waits ? TimeSpan.FromHours(3) : null);

    public Task<TimeSpan?> CountAsync(Email address, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task ForgetAsync(Email address, CancellationToken cancellationToken) => throw new NotSupportedException();
}
