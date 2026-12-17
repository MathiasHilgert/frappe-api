using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Hosts.IntegrationTests;

internal sealed class ReadGuardedHandler : IQueryHandler<ReadGuarded, Result<string>>
{
    public ValueTask<Result<string>> Handle(ReadGuarded query, CancellationToken cancellationToken) =>
        ValueTask.FromResult<Result<string>>("guarded");
}
