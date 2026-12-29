namespace Frappe.Businesses.Contracts;

/// <summary>What a business wrote, in the closest language there is to the one of whoever the work is for.</summary>
/// <param name="Text">What it says.</param>
/// <param name="Language">The language it is in, which may be another than the one that was asked for.</param>
public sealed record BusinessText(string Text, string Language)
{
    /// <summary>Only its language: what somebody writes of a small business may hold a telephone.</summary>
    public override string ToString() => $"{nameof(BusinessText)} {Language}";
}
