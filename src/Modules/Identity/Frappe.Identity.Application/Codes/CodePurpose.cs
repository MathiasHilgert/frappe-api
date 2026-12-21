namespace Frappe.Identity.Application.Codes;

/// <summary>What a code is for. The same request would have another code for another purpose.</summary>
internal enum CodePurpose
{
    Registration = 0,
    PasswordReset = 1,
    EmailChange = 2,
}
