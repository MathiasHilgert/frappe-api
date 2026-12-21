using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.Sessions.ProveWithPassword.ProveWithPassword;

namespace Frappe.Identity.Presentation.Sessions.ProveWithPassword;

/// <summary>The password of whoever is signed in.</summary>
internal sealed record ProveWithPasswordRequest([property: MapsTo<TypedPassword>] string Password)
{
    public Result<Command> ToCommand(Origin origin)
    {
        var v = new RequestValidator();
        var password = v.Field("password", TypedPassword.Create(Password));
        return v.Build(() => new Command(password, origin));
    }

    // The generated one would put the password in a log.
    public override string ToString() => nameof(ProveWithPasswordRequest);
}
