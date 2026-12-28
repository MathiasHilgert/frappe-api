using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Closing.CloseBusiness;

/// <summary>It stops everybody who works there, so whoever closes it is asked who they are again.</summary>
[Permission(BusinessPermissions.Close), StepUp]
internal sealed record CloseBusiness : ICommand<Result<ClosureResponse>>;
