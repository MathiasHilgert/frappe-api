using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>Somebody comes in.</summary>
[Public, Audited(Kind = AuditKind.Session)]
internal sealed record EnterWorkshop : ICommand<Result<string>>;
