using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset.ConfirmPasswordReset;

namespace Frappe.Identity.Presentation.PasswordResets.ConfirmPasswordReset;

/// <summary>The six digits of the mail, and the password to have from now on.</summary>
/// <param name="Code">The six digits.</param>
/// <param name="Password">Any 10 characters or more. One that is in a known leak is refused, and spends no try.</param>
internal sealed record ConfirmPasswordResetRequest(
    [property: MapsTo<OneTimeCode>] string Code,
    [property: MapsTo<NewPassword>] string Password
)
{
    public Result<Command> ToCommand(PasswordResetId reset, DeviceName? device)
    {
        var v = new RequestValidator();
        var code = v.Field("code", OneTimeCode.Create(Code));
        var password = v.Field("password", NewPassword.Create(Password));
        return v.Build(() => new Command(reset, code, password, device));
    }

    // The generated one would put the code and the password in a log.
    public override string ToString() => nameof(ConfirmPasswordResetRequest);
}
