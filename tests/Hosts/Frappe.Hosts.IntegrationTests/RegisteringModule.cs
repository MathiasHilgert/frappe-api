using System.Reflection;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A module while it registers itself, without the assemblies of one.</summary>
internal sealed record RegisteringModule(string Name, IServiceCollection Services, IConfiguration Configuration)
    : IModuleBuilder
{
    public RegisteringModule(string name, IServiceCollection services)
        : this(name, services, new ConfigurationBuilder().Build()) { }

    public IReadOnlyList<Assembly> Assemblies => [];
}
