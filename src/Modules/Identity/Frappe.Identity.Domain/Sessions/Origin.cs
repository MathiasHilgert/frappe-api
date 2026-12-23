namespace Frappe.Identity.Domain.Sessions;

/// <summary>
/// Where somebody signs in from: an address, or its network. Failures are counted by it, and this
/// module does not keep it: the audit does, for as long as an address lasts there.
/// </summary>
internal sealed record Origin(string Value)
{
    // It says where a person is: it never appears in a log or a debugger string.
    public override string ToString() => "***";
}
