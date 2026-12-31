namespace Frappe.Cli.Scaffolding;

/// <summary>The titles of the errors of a module: what a person is told that happened.</summary>
internal static class ErrorTextFiles
{
    private static readonly TextFiles Texts = new("ErrorTexts");

    public static void Create(Workspace files, ModuleFolder module) => Texts.Create(files, module);

    /// <summary>Says the errors a new aggregate is created with.</summary>
    public static void AddAggregate(Workspace files, Aggregate aggregate)
    {
        var (module, contract) = (aggregate.Module, aggregate.Contract);
        Texts.Add(files, module, $"{contract}.not_found", $"The {Words.Sentence(aggregate.Name)} was not found");
        Texts.Add(files, module, $"{contract}_name.blank", "The name is blank");
        Texts.Add(files, module, $"{contract}_name.too_long", "The name is too long");
    }
}
