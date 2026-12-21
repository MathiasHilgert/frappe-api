using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.Passwords.ChangePassword.ChangePassword;

namespace Frappe.Identity.Presentation.Passwords.ChangePassword;

/// <summary>The password to have from now on.</summary>
internal sealed record ChangePasswordRequest([property: MapsTo<NewPassword>] string Password)
{
    public Result<Command> ToCommand()
    {
        var v = new RequestValidator();
        var password = v.Field("password", NewPassword.Create(Password));
        return v.Build(() => new Command(password));
    }

    // The generated one would put the password in a log.
    public override string ToString() => nameof(ChangePasswordRequest);
}
