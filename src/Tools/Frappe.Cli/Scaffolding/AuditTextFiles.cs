namespace Frappe.Cli.Scaffolding;

/// <summary>The texts the audit calls the actions and the aggregates of a module by.</summary>
internal static class AuditTextFiles
{
    private static readonly TextFiles Texts = new("AuditTexts");

    public static void Create(Workspace files, ModuleFolder module) => Texts.Create(files, module);

    /// <summary>Names a command or a query.</summary>
    public static void AddAction(Workspace files, ModuleFolder module, string message) =>
        Add(files, module, "action", message);

    /// <summary>Names an aggregate and the only field a new one has.</summary>
    public static void AddResource(Workspace files, ModuleFolder module, string aggregate)
    {
        Add(files, module, "resource", aggregate);
        AddField(files, module, aggregate, "Name");
    }

    /// <summary>Names a field of an aggregate.</summary>
    public static void AddField(Workspace files, ModuleFolder module, string aggregate, string field) =>
        Add(files, module, $"field.{Words.Snake(aggregate)}", field);

    private static void Add(Workspace files, ModuleFolder module, string what, string name)
    {
        var words = Words.Snake(name).Replace('_', ' ');
        Texts.Add(files, module, $"{what}.{Words.Snake(name)}", char.ToUpperInvariant(words[0]) + words[1..]);
    }
}
