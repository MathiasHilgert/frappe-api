using System.Globalization;
using System.Text;

namespace Frappe.Platform.Domain;

/// <summary>
/// A name as people type it when they look for it: no accents and no capitals. What is stored and what is asked are
/// folded the same way, so <c>cordoba</c> finds <c>Córdoba</c>.
/// </summary>
public static class SearchText
{
    /// <summary>The name without accents, capitals nor the spaces around it.</summary>
    /// <param name="text">What was written.</param>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var folded = new StringBuilder(text.Length);
        foreach (var letter in text.Trim().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
                folded.Append(char.ToLowerInvariant(letter));
        }

        return folded.ToString().Normalize(NormalizationForm.FormC);
    }
}
