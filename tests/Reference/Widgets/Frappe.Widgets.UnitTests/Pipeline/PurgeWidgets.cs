using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>A message only the platform may run.</summary>
[System]
internal sealed record PurgeWidgets : ICommand<Result>;
