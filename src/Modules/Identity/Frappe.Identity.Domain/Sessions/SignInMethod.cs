namespace Frappe.Identity.Domain.Sessions;

/// <summary>How whoever opened a session proved who they are.</summary>
internal enum SignInMethod
{
    Password = 0,

    /// <summary>With the code sent to their address, when they register or choose another password.</summary>
    EmailCode = 1,

    /// <summary>With a link another module sent to their address, when they register from it.</summary>
    AddressProof = 2,
}
