namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>Not a command or a query, so it carries no policy: the pipeline must deny it.</summary>
internal sealed record UndeclaredMessage;
