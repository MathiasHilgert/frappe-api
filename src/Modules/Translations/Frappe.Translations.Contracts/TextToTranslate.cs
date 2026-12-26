namespace Frappe.Translations.Contracts;

/// <summary>A text to translate, and what a translator would have to know of it.</summary>
/// <param name="Key">What the module that asks calls it by. It comes back with the translation.</param>
/// <param name="Text">What it says. Never a name, a mail or an address of a person.</param>
/// <param name="Kind">What it is, in the language of the text: <c>Nombre de un plato en una carta</c>.</param>
/// <param name="Surrounding">What is around it, in the same language: <c>Categoría: Entradas</c>.</param>
public sealed record TextToTranslate(string Key, string Text, string Kind, IReadOnlyList<string> Surrounding);
