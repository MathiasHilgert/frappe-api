using Microsoft.Extensions.Logging;

namespace Frappe.Widgets.UnitTests.Pipeline;

internal sealed record CapturedLog(string Category, LogLevel Level, string Message);
