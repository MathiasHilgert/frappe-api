namespace Frappe.Audit.Domain.Retention;

/// <summary>A stretch of the audit that ends whole: a week of addresses, or a month of anything else.</summary>
/// <param name="Kind">Of what.</param>
/// <param name="Starts">Its first day, in UTC.</param>
internal sealed record KeptPeriod(KeptKind Kind, DateOnly Starts)
{
    /// <summary>The day after its last one.</summary>
    public DateOnly Ends => Kind == KeptKind.Address ? Starts.AddDays(7) : Starts.AddMonths(1);

    public bool Holds(DateOnly day) => day >= Starts && day < Ends;
}
