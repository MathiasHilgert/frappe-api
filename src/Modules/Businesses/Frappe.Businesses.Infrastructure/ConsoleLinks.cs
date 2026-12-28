using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Options;

namespace Frappe.Businesses.Infrastructure;

internal sealed class ConsoleLinks(IOptions<ConsoleOptions> console) : IConsoleLinks
{
    public Uri Invitation(string token) => console.Value.At($"invitations#token={token}");

    public Uri Owners(BusinessId business) => console.Value.At($"businesses/{business.Value:D}/owners");
}
