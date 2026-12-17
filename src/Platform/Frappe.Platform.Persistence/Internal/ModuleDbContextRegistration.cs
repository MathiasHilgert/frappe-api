namespace Frappe.Platform.Persistence.Internal;

/// <summary>A module's DbContext, as its <c>IModule</c> registered it.</summary>
/// <param name="Module">The module's name, which is also its schema.</param>
/// <param name="Context">The DbContext type.</param>
internal sealed record ModuleDbContextRegistration(string Module, Type Context);
