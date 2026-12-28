using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Platform.Modules;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure;

internal sealed class ConsoleLinks(IOptions<ConsoleOptions> console) : IConsoleLinks
{
    public Uri SignIn => console.Value.At("sign-in");

    public Uri ForgotPassword => console.Value.At("forgot-password");

    public Uri ChoosePassword(PasswordResetId reset, OneTimeCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return console.Value.At($"choose-password#reset={reset.Value:D}&code={code.Value}");
    }

    public Uri ConfirmEmail(EmailChangeId change, OneTimeCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return console.Value.At($"confirm-email#change={change.Value:D}&code={code.Value}");
    }

    public Uri Activate(OneTimeCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return console.Value.At($"activate#code={code.Value}");
    }
}
