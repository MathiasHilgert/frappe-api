using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Ports;

/// <summary>Where a mail sends whoever reads it: the pages of the console, and support.</summary>
internal interface IConsoleLinks
{
    /// <summary>The address somebody writes to when something was not them.</summary>
    string Support { get; }

    /// <summary>What a button opens to write to that address.</summary>
    Uri WriteToSupport { get; }

    /// <summary>
    /// The page of an invitation. Its token goes after the <c>#</c>, which a browser sends to no server.
    /// </summary>
    Uri Invitation(string token);

    /// <summary>The page with the owners of a business.</summary>
    Uri Owners(BusinessId business);

    /// <summary>The page where a business is offered to one of its owners.</summary>
    Uri OwnershipTransfer(BusinessId business);

    /// <summary>The page of a business.</summary>
    Uri Business(BusinessId business);
}
