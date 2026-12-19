using System.Reflection;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Dependencies.Tests;

/// <summary>What a module registers into, with nothing configured.</summary>
internal sealed class ModuleUnderTest : IModuleBuilder
{
    public string Name => "tests";

    public IServiceCollection Services { get; } = new ServiceCollection();

    public IConfiguration Configuration { get; } = new ConfigurationBuilder().Build();

    public IReadOnlyList<Assembly> Assemblies { get; } = [typeof(ModuleUnderTest).Assembly];
}
