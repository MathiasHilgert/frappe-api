using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Application.Technicians.GetOwnTechnician;

/// <summary>It names nobody: there is no way to ask for another technician.</summary>
[Self]
internal sealed record GetOwnTechnician : IQuery<Result<TechnicianResponse>>;
