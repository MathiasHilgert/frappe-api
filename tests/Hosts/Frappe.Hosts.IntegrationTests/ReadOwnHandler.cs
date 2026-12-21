using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Hosts.IntegrationTests;

internal sealed class ReadOwnHandler : IQueryHandler<ReadOwn, Result<string>>
{
    public ValueTask<Result<string>> Handle(ReadOwn query, CancellationToken cancellationToken) =>
        ValueTask.FromResult<Result<string>>("own");
}
