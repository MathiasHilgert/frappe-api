using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Hosts.IntegrationTests;

[Permission("hosts.guarded.read")]
internal sealed record ReadGuarded : IQuery<Result<string>>;
