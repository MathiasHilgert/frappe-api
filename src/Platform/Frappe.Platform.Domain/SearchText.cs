using System.Globalization;
using System.Text;

namespace Frappe.Platform.Domain;

/// <summary>
/// A name as people type it when they look for it: no accents and no capitals. What is stored and what is asked are
/// folded the same way, so <c>cordoba</c> finds <c>Córdoba</c>.
/// </summary>
public static class SearchText
{
    private const int SharpS = 0x00DF;
    private const int CapitalSharpS = 0x1E9E;

    /// <summary>The name without accents, capitals nor the spaces around it.</summary>
    /// <param name="text">What was written.</param>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var folded = new StringBuilder(text.Length);
        foreach (var letter in text.Trim().Normalize(NormalizationForm.FormD).EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(letter) is UnicodeCategory.NonSpacingMark)
                continue;

            // By its capital, since two small letters may share one: a sigma is written in another way at the end of a word. The sharp s of
            // German has none, and is written with two.
            if (letter.Value is SharpS or CapitalSharpS)
                folded.Append("ss");
            else
                folded.Append(Rune.ToLowerInvariant(Rune.ToUpperInvariant(letter)));
        }

        return folded.ToString().Normalize(NormalizationForm.FormC);
    }
}
