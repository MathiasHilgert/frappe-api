namespace Frappe.Translations.UnitTests.Texts;

internal static class TextFixtures
{
    public static readonly Locale Spanish = Tag("es");
    public static readonly Locale English = Tag("en");
    public static readonly Locale German = Tag("de");
    public static readonly BatchLimits Limits = new(Texts: 3, Bytes: 200);

    public static Locale Tag(string value) => Locale.Create(value).Value;

    public static TextContext Dish(string category = "Entradas") =>
        TextContext.Create("Nombre de un plato", [$"Categoría: {category}"]).Value;

    public static SourceText Text(string key, string text, TextContext? context = null) =>
        new(key, TranslatableText.Create(text).Value, context ?? Dish());

    public static TextBatch Batch(params SourceText[] texts) =>
        TextBatch.Create(Spanish, texts, new(Texts: 50, Bytes: 64 * 1024)).Value;
}
