using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

/// <summary>The pages of the console that the button of a mail opens.</summary>
internal interface IConsoleLinks
{
    /// <summary>
    /// The page of an invitation. Its token goes after the <c>#</c>, which a browser sends to no server.
    /// </summary>
    Uri Invitation(string token);

    /// <summary>The page with the owners of a business.</summary>
    Uri Owners(BusinessId business);
}
