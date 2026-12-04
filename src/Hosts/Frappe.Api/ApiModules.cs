namespace Frappe.Api;

/// <summary>Every module the Api host composes, each named once and explicitly (S3); modules are never discovered by scanning.</summary>
internal static class ApiModules
{
    /// <summary>The modules, in the order they are added; no module depends on that order (S5).</summary>
    public static IReadOnlyList<ModuleEntry> All { get; } = [];

    /// <summary>Runs every entry's Add once, in order, on <paramref name="builder"/>.</summary>
    public static void AddTo(this IReadOnlyList<ModuleEntry> entries, IHostApplicationBuilder builder)
    {
        foreach (var entry in entries)
        {
            entry.Add(builder);
        }
    }

    /// <summary>
    /// Runs every entry's Map on <paramref name="routes"/> itself, whatever the previous Map returned, so no module nests another's routes.
    /// </summary>
    public static void MapTo(this IReadOnlyList<ModuleEntry> entries, IEndpointRouteBuilder routes)
    {
        foreach (var entry in entries)
        {
            entry.Map?.Invoke(routes);
        }
    }
}
