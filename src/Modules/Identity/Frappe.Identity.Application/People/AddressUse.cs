namespace Frappe.Identity.Application.People;

/// <summary>What an address and a link that was sent to it were used for.</summary>
internal enum AddressUse
{
    None = 0,

    /// <summary>An account has the address now.</summary>
    HasAccount = 1,

    /// <summary>An account was made with the link, and has another address now.</summary>
    LinkUsed = 2,
}
