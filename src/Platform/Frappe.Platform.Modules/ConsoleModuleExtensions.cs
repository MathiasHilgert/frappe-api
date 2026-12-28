using Frappe.Platform.Modules.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Modules;

public static class ConsoleModuleExtensions
{
    /// <summary>
    /// Says that this module writes links to the console, so a host with it does not start without knowing where the
    /// console is. Every module that says it reads the one address, <see cref="ConsoleOptions"/>.
    /// </summary>
    public static IModuleBuilder LinksToConsole(this IModuleBuilder module)
    {
        ArgumentNullException.ThrowIfNull(module);
        module.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<ConsoleOptions>, ConsoleOptionsValidator>()
        );
        module
            .Services.AddOptions<ConsoleOptions>()
            .Bind(module.Configuration.GetSection(ConsoleOptions.Section))
            .ValidateOnStart();
        return module;
    }
}
