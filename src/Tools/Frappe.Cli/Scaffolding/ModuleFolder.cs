namespace Frappe.Cli.Scaffolding;

/// <summary>Where a module lives in the repository, and the names that follow from its own.</summary>
/// <param name="Root">The repository root.</param>
/// <param name="Name">The module's name, for example <c>Orders</c>.</param>
internal sealed record ModuleFolder(string Root, string Name)
{
    /// <summary>The module's schema and the first word of every name it puts on the wire.</summary>
    public string Schema { get; } = Words.Lower(Name);

    public string Source => Path.Combine(Root, "src", "Modules", Name);

    public string Tests => Path.Combine(Root, "tests", "Modules", Name);

    public string Domain => Layer("Domain");

    public string Application => Layer("Application");

    public string Infrastructure => Layer("Infrastructure");

    public string Presentation => Layer("Presentation");

    public string Contracts => Layer("Contracts");

    public string UnitTests => Path.Combine(Tests, $"Frappe.{Name}.UnitTests");

    public string IntegrationTests => Path.Combine(Tests, $"Frappe.{Name}.IntegrationTests");

    /// <summary>A module that exists.</summary>
    public static ModuleFolder Open(string root, string name)
    {
        ModuleFolder module = new(root, name);
        if (Directory.Exists(module.Infrastructure))
            return module;

        throw new InvalidOperationException(
            $"There is no module '{name}' under src/Modules. Create it with `frappe new module {name}`."
        );
    }

    private string Layer(string layer) => Path.Combine(Source, $"Frappe.{Name}.{layer}");
}
