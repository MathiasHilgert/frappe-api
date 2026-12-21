using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.PasswordResets;
using Microsoft.Extensions.Options;

namespace Frappe.Identity.Infrastructure;

internal sealed class ConsoleLinks(IOptions<IdentityOptions> options) : IConsoleLinks
{
    public Uri SignIn => At("sign-in");

    public Uri ForgotPassword => At("forgot-password");

    public Uri ChoosePassword(PasswordResetId reset, OneTimeCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return At($"choose-password#reset={reset.Value:D}&code={code.Value}");
    }

    public Uri ConfirmEmail(EmailChangeId change, OneTimeCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return At($"confirm-email#change={change.Value:D}&code={code.Value}");
    }

    public Uri Activate(OneTimeCode code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return At($"activate#code={code.Value}");
    }

    private Uri At(string page) => new(options.Value.Console!, page);
}
