using Microsoft.CodeAnalysis.CSharp;

namespace Frappe.Cli.Scaffolding;

/// <summary>An aggregate and every name that follows from its own.</summary>
/// <param name="Module">The module it belongs to.</param>
/// <param name="Name">Its name in singular, for example <c>Order</c>.</param>
internal sealed record Aggregate(ModuleFolder Module, string Name)
{
    /// <summary>The folder of its use cases, the set in the DbContext and, in other cases, the table and the route.</summary>
    public string Plural { get; } = Words.Plural(Name);

    public string Id => Name + "Id";

    public string Errors => Name + "Errors";

    public string Repository => $"I{Name}Repository";

    public string Table => Words.Snake(Plural);

    public string Route => Words.Kebab(Plural);

    /// <summary>The first two words of a permission, an event or an error code.</summary>
    public string Contract => $"{Module.Schema}.{Words.Snake(Name)}";

    /// <summary>The name of a variable that holds one.</summary>
    public string One => Identifier(Words.Camel(Name));

    /// <summary>The name of a variable that holds its repository.</summary>
    public string Many => Identifier(Words.Camel(Plural));

    public string IdVariable => Words.Camel(Id);

    public string File => Path.Combine(Module.Domain, Plural, Name + ".cs");

    public bool Exists => System.IO.File.Exists(File);

    public static Aggregate Of(ModuleFolder module, string name)
    {
        if (!Words.IsPascal(name))
            throw new InvalidOperationException($"'{name}' is not a name in PascalCase, for example Order.");
        if (string.Equals(name, module.Name, StringComparison.Ordinal))
            throw new InvalidOperationException(
                $"An aggregate cannot have the name of its module: '{name}' would mean the namespace Frappe.{name}."
            );

        return new(module, name);
    }

    /// <summary>The namespace of a layer's folder for this aggregate.</summary>
    public string Namespace(string layer) => $"Frappe.{Module.Name}.{layer}.{Plural}";

    /// <summary>Fails with the next thing to do when the aggregate is not there yet.</summary>
    public Aggregate Required()
    {
        if (Exists)
            return this;

        var command = $"frappe new command {Module.Name} Create{Name} --aggregate {Name}";
        throw new InvalidOperationException(
            $"There is no aggregate {Name} in {Module.Name}. Create it with its first command, for example `{command}`."
        );
    }

    private static string Identifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;
}
