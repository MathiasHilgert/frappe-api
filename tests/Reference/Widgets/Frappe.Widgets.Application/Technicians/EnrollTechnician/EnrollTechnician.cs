using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Technicians.EnrollTechnician;

/// <summary>Whoever is signed in becomes a technician.</summary>
[Self]
internal sealed record EnrollTechnician(ContactEmail Email) : ICommand<Result>;
