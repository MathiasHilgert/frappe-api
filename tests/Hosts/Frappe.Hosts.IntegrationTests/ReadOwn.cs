using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Hosts.IntegrationTests;

[Self]
internal sealed record ReadOwn : IQuery<Result<string>>;
