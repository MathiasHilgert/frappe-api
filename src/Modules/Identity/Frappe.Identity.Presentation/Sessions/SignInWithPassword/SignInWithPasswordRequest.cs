using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.Sessions.SignInWithPassword.SignInWithPassword;

namespace Frappe.Identity.Presentation.Sessions.SignInWithPassword;

/// <summary>Who somebody says they are, and what proves it.</summary>
internal sealed record SignInWithPasswordRequest(
    [property: MapsTo<Email>] string Email,
    [property: MapsTo<TypedPassword>] string Password
)
{
    public Result<Command> ToCommand(DeviceName? device, Origin origin)
    {
        var v = new RequestValidator();
        var email = v.Field("email", Domain.Subjects.Email.Create(Email));
        var password = v.Field("password", TypedPassword.Create(Password));
        return v.Build(() => new Command(email, password, device, origin));
    }

    // The generated one would put the password in a log.
    public override string ToString() => nameof(SignInWithPasswordRequest);
}
