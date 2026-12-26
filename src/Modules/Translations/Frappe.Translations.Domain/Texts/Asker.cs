using Frappe.Platform.Domain;

namespace Frappe.Translations.Domain.Texts;

/// <summary>The module that asks for a text. It is only counted: nothing is decided with it.</summary>
internal sealed record Asker : IValueObject<string>
{
    /// <summary>Whoever does not say it.</summary>
    public static readonly Asker Unknown = new("unknown");

    private Asker(string value) => Value = value;

    public string Value { get; }

    public static Asker Of(string? module) => string.IsNullOrWhiteSpace(module) ? Unknown : new(module);
}
