using System.ComponentModel.DataAnnotations;

namespace Frappe.Translations.Infrastructure;

/// <summary>What whoever runs the platform may change of the module.</summary>
internal sealed class TranslationsOptions
{
    public const string Section = "Translations";

    /// <summary>How long a translation is remembered for whoever asks for the same.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "365.00:00:00")]
    public TimeSpan Remembered { get; set; } = TimeSpan.FromDays(30);

    /// <summary>How long somebody who asked on the spot waits.</summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "00:00:30")]
    public TimeSpan Patience { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How long a text stays without a change before it is translated, when nobody waits for it.</summary>
    [Range(typeof(TimeSpan), "00:00:00", "1.00:00:00")]
    public TimeSpan Quiet { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>How long a text is asked for, while nobody translates it.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "7.00:00:00")]
    public TimeSpan Life { get; set; } = TimeSpan.FromDays(1);

    /// <summary>How long a language is of the worker that translates it: one that died leaves it to another then.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan Lease { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>The most texts translated at once. DeepL took 50 in a second.</summary>
    [Range(1, 50)]
    public int MostTexts { get; set; } = 50;

    /// <summary>The most bytes translated at once, contexts included. DeepL takes 128 KiB.</summary>
    [Range(1, 100 * 1024)]
    public int MostBytes { get; set; } = 64 * 1024;
}
