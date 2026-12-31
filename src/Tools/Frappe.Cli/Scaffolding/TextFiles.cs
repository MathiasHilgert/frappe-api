namespace Frappe.Cli.Scaffolding;

/// <summary>
/// The files where a module writes one kind of texts of the system, one for each language. The English of a new text
/// follows from a name. Nobody can guess the Spanish one, so it is left marked, and a test fails until a person writes
/// it.
/// </summary>
/// <param name="kind">How the name of the files ends: <c>AuditTexts</c>.</param>
internal sealed class TextFiles(string kind)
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

    public void Create(Workspace files, ModuleFolder module)
    {
        foreach (var language in Languages)
            files.Create(FileOf(module, language), Empty + End);
    }

    public void Add(Workspace files, ModuleFolder module, string name, string text)
    {
        foreach (var language in Languages)
        {
            if (!files.Exists(FileOf(module, language)))
                files.Create(FileOf(module, language), Empty + End);

            var value = language.Length == 0 ? text : Pending + text;
            files.Change(FileOf(module, language), file =>
                file.Insert(
                    file.LastIndexOf(End, StringComparison.Ordinal),
                    $"""
                      <data name="{name}" xml:space="preserve">
                        <value>{value}</value>
                      </data>

                    """
                )
            );
        }
    }

    private string FileOf(ModuleFolder module, string language) =>
        Path.Combine(module.Application, $"{module.Name}{kind}{language}.resx");
}
