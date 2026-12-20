using Frappe.Platform.Domain;

namespace Frappe.Geo.Domain.Languages;

/// <summary>A language content can be written in. It says nothing about the languages of the system's own texts.</summary>
internal sealed class Language : Entity<LanguageTag>
{
    private Language(LanguageTag id, LocalizedText name, string ownName, TextDirection direction, bool isRetired)
        : base(id)
    {
        Name = name;
        OwnName = ownName;
        Direction = direction;
        IsRetired = isRetired;
    }

    public LocalizedText Name { get; private set; }

    /// <summary>What its speakers call it: <c>Português</c>.</summary>
    public string OwnName { get; private set; }

    public TextDirection Direction { get; private set; }

    /// <summary>No longer offered. It is never deleted: whoever stored its tag can still read its name.</summary>
    public bool IsRetired { get; private set; }

    public static Language List(LanguageTag tag, LocalizedText name, string ownName, TextDirection direction) =>
        new(tag, name, ownName, direction, isRetired: false);

    public void Describe(LocalizedText name, string ownName, TextDirection direction)
    {
        Name = name;
        OwnName = ownName;
        Direction = direction;
        IsRetired = false;
    }

    public void Retire() => IsRetired = true;
}
