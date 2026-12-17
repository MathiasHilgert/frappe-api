using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;

namespace Frappe.Hosts.IntegrationTests;

internal sealed class ReadEverythingHandler : IQueryHandler<ReadEverything, Result<string>>
{
    public ValueTask<Result<string>> Handle(ReadEverything query, CancellationToken cancellationToken) =>
        ValueTask.FromResult<Result<string>>("everything");
}
