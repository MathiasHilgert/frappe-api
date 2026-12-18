using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Hosts.IntegrationTests;

[Public]
internal sealed record ReadEverything : IQuery<Result<string>>;
