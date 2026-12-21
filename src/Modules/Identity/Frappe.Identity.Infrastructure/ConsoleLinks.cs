using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Registrations;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure;

internal sealed class ConsoleLinks(IOptions<IdentityOptions> options) : IConsoleLinks
{
    public Uri SignIn => At("sign-in");

    public Uri Activate(RegistrationId registration, OneTimeCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return At($"activate#registration={registration.Value:D}&code={code.Value}");
    }

    private Uri At(string page) => new(options.Value.Console!, page);
}
