using System.Text.Json;
using Frappe.Branches.Application.Ports;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Infrastructure.Translations;

/// <summary>What <c>text-context.json</c> says. It is read once: only a deployment changes it.</summary>
internal sealed class TextContext : ITextContext
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public TextContext()
    {
        using var file = typeof(TextContext).Assembly.GetManifestResourceStream("text-context.json")!;
        var written = JsonSerializer.Deserialize<Written>(file, Json)!;
        Description = LocalizedText.Create(written.Description).Value;
        TypeOfBranch = LocalizedText.Create(written.TypeOfBranch).Value;
    }

    public LocalizedText Description { get; }

    public LocalizedText TypeOfBranch { get; }

    private sealed record Written(
        IReadOnlyDictionary<string, string> Description,
        IReadOnlyDictionary<string, string> TypeOfBranch
    );
}
