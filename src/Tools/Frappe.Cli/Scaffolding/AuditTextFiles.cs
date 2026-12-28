namespace Frappe.Cli.Scaffolding;

/// <summary>
/// The texts the audit calls the actions and the aggregates of a module by. The English one follows from the name. Nobody
/// can guess the Spanish one, so it is left marked, and a test fails until a person writes it.
/// </summary>
internal static class AuditTextFiles
{
    /// <summary>What a text that nobody translated yet starts with.</summary>
    public const string Pending = "[es] ";

    private const string End = "</root>\n";

    private const string Empty = """
        <?xml version="1.0" encoding="utf-8"?>
        <root>
          <resheader name="resmimetype">
            <value>text/microsoft-resx</value>
          </resheader>
          <resheader name="version">
            <value>2.0</value>
          </resheader>
          <resheader name="reader">
            <value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
          </resheader>
          <resheader name="writer">
            <value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
          </resheader>

        """;

    private static readonly string[] Languages = [string.Empty, ".es"];

    public static void Create(Workspace files, ModuleFolder module)
    {
        foreach (var language in Languages)
            files.Create(FileOf(module, language), Empty + End);
    }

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
        var text = char.ToUpperInvariant(words[0]) + words[1..];
        foreach (var language in Languages)
        {
            if (!files.Exists(FileOf(module, language)))
                files.Create(FileOf(module, language), Empty + End);

            var value = language.Length == 0 ? text : Pending + text;
            files.Change(FileOf(module, language), file =>
                file.Insert(
                    file.LastIndexOf(End, StringComparison.Ordinal),
                    $"""
                      <data name="{what}.{Words.Snake(name)}" xml:space="preserve">
                        <value>{value}</value>
                      </data>

                    """
                )
            );
        }
    }

    private static string FileOf(ModuleFolder module, string language) =>
        Path.Combine(module.Application, $"{module.Name}AuditTexts{language}.resx");
}
