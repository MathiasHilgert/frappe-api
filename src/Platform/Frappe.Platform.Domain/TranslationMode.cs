namespace Frappe.Platform.Domain;

/// <summary>How a text gets its translations. Whoever writes the text chooses it.</summary>
public enum TranslationMode
{
    /// <summary>On its own, to every language, each time the original changes.</summary>
    Automatic = 0,

    /// <summary>Only when somebody writes a translation, or asks for one.</summary>
    Manual = 1,

    /// <summary>It is read as it was written in every language: a brand, the name of a dish of the house.</summary>
    Original = 2,
}
