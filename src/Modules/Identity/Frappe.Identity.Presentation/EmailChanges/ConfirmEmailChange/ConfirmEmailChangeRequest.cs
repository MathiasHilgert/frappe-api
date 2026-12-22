using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Command = Frappe.Identity.Application.EmailChanges.ConfirmEmailChange.ConfirmEmailChange;

namespace Frappe.Identity.Presentation.EmailChanges.ConfirmEmailChange;

/// <summary>The six digits of the mail.</summary>
internal sealed record ConfirmEmailChangeRequest([property: MapsTo<OneTimeCode>] string Code)
{
    public Result<Command> ToCommand(EmailChangeId change)
    {
        var v = new RequestValidator();
        var code = v.Field("code", OneTimeCode.Create(Code));
        return v.Build(() => new Command(change, code));
    }

    // The generated one would put the code in a log.
    public override string ToString() => nameof(ConfirmEmailChangeRequest);
}
