using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Application.Widgets.ArchiveStaleWidgets;

/// <summary>Archives the widgets nobody has touched in a year.</summary>
/// <param name="AsOf">The tick that asked, never the current time: repeating it gives the same result.</param>
[System]
internal sealed record ArchiveStaleWidgets(DateTimeOffset AsOf) : ICommand<Result>;
