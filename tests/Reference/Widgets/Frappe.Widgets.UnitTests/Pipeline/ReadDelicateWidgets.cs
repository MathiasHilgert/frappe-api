using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>What nobody reads without leaving a trace.</summary>
[Permission("widgets.widget.view"), Audited]
internal sealed record ReadDelicateWidgets : IQuery<Result<string>>;
