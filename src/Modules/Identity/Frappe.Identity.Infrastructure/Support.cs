using Frappe.Identity.Application.Ports;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure;

internal sealed class Support(IOptions<IdentityOptions> options) : ISupport
{
    public string Address => options.Value.Support;
}
