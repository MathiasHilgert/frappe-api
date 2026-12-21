namespace Frappe.Identity.Application.Codes;

/// <summary>What happened with a code, for the metrics.</summary>
internal enum CodeOutcome
{
    Asked = 0,
    Accepted = 1,
    Refused = 2,
}
