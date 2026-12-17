namespace Frappe.Cli.Alerts;

/// <summary>
/// One condition of a multi-window, multi-burn-rate alert. The long window says that budget is really being
/// spent; the short one, that it still is, so the alert stops soon after the problem does.
/// </summary>
/// <param name="Rate">How many times faster than the objective allows the budget is spent.</param>
/// <param name="Long">The long window.</param>
/// <param name="Short">The short window, a twelfth of the long one.</param>
/// <param name="Severity">Whether it wakes someone up or waits for office hours.</param>
internal sealed record BurnWindow(decimal Rate, string Long, string Short, string Severity)
{
    /// <summary>The windows the Google SRE workbook recommends for a 30-day budget.</summary>
    public static IReadOnlyList<BurnWindow> All { get; } =
    [
        new(14.4m, "1h", "5m", AlertRules.Page),
        new(6m, "6h", "30m", AlertRules.Page),
        new(3m, "1d", "2h", AlertRules.Ticket),
        new(1m, "3d", "6h", AlertRules.Ticket),
    ];
}
