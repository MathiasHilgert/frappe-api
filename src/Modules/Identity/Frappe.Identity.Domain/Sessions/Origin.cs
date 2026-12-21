namespace Frappe.Identity.Domain.Sessions;

/// <summary>
/// Where somebody signs in from: an address, or its network. Failures are counted by it, and nothing keeps it.
/// </summary>
internal sealed record Origin(string Value)
{
    // It says where a person is: it never appears in a log or a debugger string.
    public override string ToString() => "***";
}
