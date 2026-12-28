using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.SuspendBusiness;

/// <summary>Whoever runs the platform stops the business of the work, and its owners are told why.</summary>
[System]
internal sealed record SuspendBusiness(SuspensionReason Reason) : ICommand<Result>;
