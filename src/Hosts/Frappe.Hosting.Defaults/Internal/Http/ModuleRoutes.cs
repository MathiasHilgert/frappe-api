namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>Says which module a route belongs to. Every route a module maps carries it.</summary>
/// <param name="Module">The name of the module.</param>
internal sealed record ModuleRoutes(string Module);
