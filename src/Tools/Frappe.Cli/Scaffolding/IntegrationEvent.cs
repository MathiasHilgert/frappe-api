namespace Frappe.Cli.Scaffolding;

/// <summary>An event in a module's Contracts project, read from its code.</summary>
/// <param name="Owner">The module that publishes it.</param>
/// <param name="Name">Its name, for example <c>OrderPlacedV1</c>.</param>
/// <param name="Fields">What it carries: plain values only.</param>
internal sealed record IntegrationEvent(ModuleFolder Owner, string Name, IReadOnlyList<Field> Fields)
{
    public string Namespace => $"Frappe.{Owner.Name}.Contracts.Events";

    /// <summary>Its name without the version, which names the subscriber.</summary>
    public string Fact => Name.TrimEnd([.. "0123456789"])[..^1];

    /// <summary>Reads an event.</summary>
    /// <param name="files">The workspace.</param>
    /// <param name="module">The module that will react, which owns an event named without another module.</param>
    /// <param name="reference"><c>OrderPlacedV1</c>, or <c>Orders.OrderPlacedV1</c> when another module publishes it.</param>
    public static IntegrationEvent Find(Workspace files, ModuleFolder module, string reference)
    {
        var parts = reference.Split('.');
        var owner = parts.Length == 2 ? ModuleFolder.Open(module.Root, parts[0]) : module;
        var name = parts[^1];
        if (files.Find(owner.Contracts, name + ".cs") is not [var path, ..])
            throw new InvalidOperationException(
                $"{owner.Name} publishes no {name}. Create it with `frappe new event {owner.Name} <DomainEvent>`."
            );

        return new(owner, name, Field.Of(files, owner, files.Read(path), name));
    }

    /// <summary>Whether it names one aggregate of a kind.</summary>
    public bool Names(Aggregate aggregate) =>
        Fields.Any(field => field.Type is "Guid" && string.Equals(field.Name, aggregate.Id, StringComparison.Ordinal));

    /// <summary>C# for one event, about the aggregate a test holds in <paramref name="id"/>.</summary>
    public string Sample(Aggregate aggregate, string id) =>
        $"new {Name}({string.Join(", ", Fields.Select(field =>
            string.Equals(field.Name, aggregate.Id, StringComparison.Ordinal) ? id : field.Sample))})";
}
