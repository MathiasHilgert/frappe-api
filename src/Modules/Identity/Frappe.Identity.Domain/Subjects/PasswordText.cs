using System.Text;

namespace Frappe.Identity.Domain.Subjects;

internal static class PasswordText
{
    /// <summary>Longer than any password there is: nobody makes the platform work on a text of a megabyte.</summary>
    public const int MaxLength = NewPassword.MaxLength * 4;

    /// <summary>
    /// One keyboard writes <c>ñ</c> as one character and another as two. Both are the same password. A text that is
    /// not valid Unicode is none.
    /// </summary>
    public static string? Normalize(string? value) =>
        value is null || value.Length > MaxLength || value.EnumerateRunes().Contains(Rune.ReplacementChar)
            ? null
            : value.Normalize(NormalizationForm.FormKC);
}
