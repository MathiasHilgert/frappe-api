using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Technicians.NameBackup;

/// <summary>Hands the calls of a technician to somebody else, so it asks who is there again.</summary>
[Self, StepUp]
internal sealed record NameBackup(ContactEmail Email) : ICommand<Result>;
