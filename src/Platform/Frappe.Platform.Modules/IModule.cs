using System.Diagnostics.CodeAnalysis;

namespace Frappe.Platform.Modules;

/// <summary>
/// The one public class of a module's Infrastructure project. It declares only what needs configuration;
/// everything else in the module is discovered by scanning its assemblies.
/// </summary>
public interface IModule
{
    /// <summary>The module's name in lower case: its schema and the first segment of its contract names.</summary>
    string Name { get; }

    [SuppressMessage(
        "Naming",
        "CA1716:Identifiers should not match keywords",
        Justification = "The authoring model names this parameter module; the rule only protects Visual Basic callers."
    )]
    void Register(IModuleBuilder module);
}
