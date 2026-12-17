using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Modules;

/// <summary>What a module registers against. Platform capabilities extend it (for example <c>AddDbContext</c>).</summary>
public interface IModuleBuilder
{
    string Name { get; }

    IServiceCollection Services { get; }

    IConfiguration Configuration { get; }

    /// <summary>The module's own assemblies: Infrastructure, and the layers it references or deploys with.</summary>
    IReadOnlyList<Assembly> Assemblies { get; }
}
