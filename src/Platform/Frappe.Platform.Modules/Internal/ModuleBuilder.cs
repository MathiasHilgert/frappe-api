using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Modules.Internal;

internal sealed class ModuleBuilder(
    string name,
    IServiceCollection services,
    IConfiguration configuration,
    IReadOnlyList<Assembly> assemblies
) : IModuleBuilder
{
    public string Name { get; } = name;

    public IServiceCollection Services { get; } = services;

    public IConfiguration Configuration { get; } = configuration;

    public IReadOnlyList<Assembly> Assemblies { get; } = assemblies;
}
