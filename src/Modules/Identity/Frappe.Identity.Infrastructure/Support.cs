using Frappe.Identity.Application.Ports;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure;

internal sealed class Support(IOptions<ConsoleOptions> options) : ISupport
{
    public string Address => options.Value.Support;
}
