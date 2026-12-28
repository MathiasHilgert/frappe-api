using System.Text.Json;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Infrastructure.Translations;

/// <summary>What <c>text-context.json</c> says. It is read once: only a deployment changes it.</summary>
internal sealed class TextContext : ITextContext
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly LocalizedText _phrase;
    private readonly LocalizedText _description;

    public TextContext()
    {
        using var file = typeof(TextContext).Assembly.GetManifestResourceStream("text-context.json")!;
        var written = JsonSerializer.Deserialize<Written>(file, Json)!;
        _phrase = LocalizedText.Create(written.Phrase).Value;
        _description = LocalizedText.Create(written.Description).Value;
        TypeOfBusiness = LocalizedText.Create(written.TypeOfBusiness).Value;
    }

    public LocalizedText TypeOfBusiness { get; }

    public LocalizedText KindOf(ProfileText text) => text is ProfileText.Phrase ? _phrase : _description;

    private sealed record Written(
        IReadOnlyDictionary<string, string> Phrase,
        IReadOnlyDictionary<string, string> Description,
        IReadOnlyDictionary<string, string> TypeOfBusiness
    );
}
