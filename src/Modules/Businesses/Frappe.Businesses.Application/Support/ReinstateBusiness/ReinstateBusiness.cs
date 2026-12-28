using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.ReinstateBusiness;

/// <summary>Whoever runs the platform lifts the suspension of the business of the work.</summary>
[System]
internal sealed record ReinstateBusiness : ICommand<Result>;
