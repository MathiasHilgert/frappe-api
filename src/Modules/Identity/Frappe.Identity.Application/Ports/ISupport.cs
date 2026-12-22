namespace Frappe.Identity.Application.Ports;

/// <summary>Whom a person writes to when something of their account was not them.</summary>
internal interface ISupport
{
    string Address { get; }
}
