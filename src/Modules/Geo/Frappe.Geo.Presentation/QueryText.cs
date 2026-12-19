using Frappe.Platform.Primitives;

namespace Frappe.Geo.Presentation;

/// <summary>
/// Text a caller wrote in a query string; the server already refuses a control character in a path. Text that holds a
/// control character, that is not valid Unicode or that is longer than any stored value names nothing in the
/// catalogue, so it is refused before anything is read.
/// </summary>
internal static class QueryText
{
    public const string InvalidCode = "geo.query.text_invalid";

    /// <summary>The longest code a route takes, as long as the column that stores it.</summary>
    public const int Code = 40;

    /// <summary>The longest text a search takes, as long as the folded name it is compared with.</summary>
    public const int Search = 200;

    public static Result<string> Of(string text, int longest)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > longest)
            return Error.Validation(InvalidCode, $"The text cannot be longer than {longest} characters.");

        return text.Any(char.IsControl) || !IsUnicode(text)
            ? Error.Validation(InvalidCode, "The text cannot hold control characters or invalid Unicode.")
            : text;
    }

    public static Result<string?> Optional(string? text, int longest)
    {
        if (text is null)
            return Result.Of<string?>(null);

        var checkedText = Of(text, longest);
        return checkedText.IsSuccess ? Result.Of<string?>(checkedText.Value) : checkedText.Error;
    }

    private static bool IsUnicode(string text)
    {
        try
        {
            _ = text.IsNormalized(System.Text.NormalizationForm.FormD);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
