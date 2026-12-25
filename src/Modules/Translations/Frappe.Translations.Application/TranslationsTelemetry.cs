using System.Diagnostics.Metrics;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Domain;
using Frappe.Translations.Application.Texts;
using Frappe.Translations.Domain.Texts;

namespace Frappe.Translations.Application;

/// <summary>The module's own metrics, and the alerts on them. No label holds a text, a subject or a business.</summary>
[Alert(
    "FrappeTranslationsBalanceLow",
    "The translator has used {{ $value | humanizePercentage }} of what its account may: at 100% nothing is translated.",
    Expression = "max(last_over_time(frappe_translations_balance_used[3h])) >= 0.8"
)]
// What waits is asked again every hour, and a little more: the window holds two of those.
[Alert(
    "FrappeTranslationsStuck",
    "Texts are not translated: {{ $labels.frappe_translations_stuck }}. Look at the log of the translator.",
    Grows = Stuck,
    By = [StuckBecause],
    Window = "150m"
)]
// With little spent, a menu that is written at once is many times the usual: under the floor nobody has to look.
[Alert(
    "FrappeTranslationsSpendUnusual",
    "{{ $value | humanize }} characters were paid for in an hour, far above the usual of the week.",
    Expression = """
        sum(increase(frappe_translations_characters_paid_total[1h])) > 50000
          and sum(increase(frappe_translations_characters_paid_total[1h]))
            > 5 * sum(increase(frappe_translations_characters_paid_total[7d])) / 168
        """
)]
internal static class TranslationsTelemetry
{
    public const string MeterName = "Frappe.Translations";

    private const string Stuck = "frappe.translations.request.stuck";
    private const string StuckBecause = "frappe.translations.stuck";
    private const string Language = "frappe.translations.language";
    private const string AskedBy = "frappe.translations.asker";
    private const string Outcome = "frappe.translations.outcome";

    private static readonly Meter Meter = new(MeterName);

    private static readonly Counter<long> Characters = Meter.CreateCounter<long>(
        "frappe.translations.characters.paid",
        description: "Characters the translator charged for, by the language they were translated to and the module that asked."
    );

    private static readonly Counter<long> Texts = Meter.CreateCounter<long>(
        "frappe.translations.texts",
        description: "Texts given in a language, by whether they were remembered or paid for."
    );

    private static readonly Histogram<double> Duration = Meter.CreateHistogram(
        "frappe.translations.call",
        unit: "s",
        description: "Time of a call to the translator, by language and outcome.",
        advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [0.25, 0.5, 1, 2, 3, 5, 10, 30] }
    );

    private static readonly Histogram<double> Waited = Meter.CreateHistogram(
        "frappe.translations.request.wait",
        unit: "s",
        description: "Time from a request to the end of each of its languages, however it ended.",
        advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [60, 90, 120, 300, 900, 3600, 14400, 86400] }
    );

    private static readonly Counter<long> StuckRequests = Meter.CreateCounter<long>(
        Stuck,
        description: "Times a request was not translated: it has waited for more than an hour, or its text is not taken. Alert when it grows."
    );

    private static readonly Gauge<double> Balance = Meter.CreateGauge<double>(
        "frappe.translations.balance.used",
        description: "The share of what the account of the translator may translate that is used, from 0 to 1. None when it has no limit."
    );

    public static void Remembered(int texts) =>
        Texts.Add(texts, new KeyValuePair<string, object?>("frappe.translations.source", "remembered"));

    public static void Paid(Asker asker, Locale language, IReadOnlyList<string> texts)
    {
        Characters.Add(texts.Sum(text => (long)text.Length), new(Language, language.Value), new(AskedBy, asker.Value));
        Texts.Add(texts.Count, new KeyValuePair<string, object?>("frappe.translations.source", "paid"));
    }

    public static void Called(Locale language, ProviderAnswer answer, TimeSpan duration) =>
        Duration.Record(
            duration.TotalSeconds,
            new(Language, language.Value),
            new(Outcome, answer.Failure?.Told() ?? "translated")
        );

    public static void Settled(TimeSpan waited, FailureReason? failure)
    {
        Waited.Record(waited.TotalSeconds, new KeyValuePair<string, object?>(Outcome, failure?.Told() ?? "translated"));
        if (failure is FailureReason.Rejected)
            StuckRequests.Add(1, new KeyValuePair<string, object?>(StuckBecause, "rejected"));
    }

    public static void Late() => StuckRequests.Add(1, new KeyValuePair<string, object?>(StuckBecause, "late"));

    public static void Used(double share) => Balance.Record(share);
}
