using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Registrations;

namespace Frappe.Identity.Application.Ports;

/// <summary>
/// The pages of the console that the button of a mail opens. What only the reader may know goes after the <c>#</c>,
/// which a browser sends to no server.
/// </summary>
internal interface IConsoleLinks
{
    Uri SignIn { get; }

    /// <summary>The page of the code of a registration, with the code already written.</summary>
    Uri Activate(RegistrationId registration, OneTimeCode code);
}
