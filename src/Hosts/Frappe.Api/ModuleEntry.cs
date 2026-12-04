namespace Frappe.Api;

/// <summary>One module the host composes: the method that adds its services, and the one that maps its routes when it serves any.</summary>
/// <param name="Add">The module's <c>Add&lt;M&gt;</c>, as a method group.</param>
/// <param name="Map">The module's <c>Map&lt;M&gt;</c>, as a method group, or <see langword="null"/> when it serves no route.</param>
internal sealed record ModuleEntry(
    Func<IHostApplicationBuilder, IHostApplicationBuilder> Add, Func<IEndpointRouteBuilder, IEndpointRouteBuilder>? Map);
