using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.PasswordResets;

namespace Frappe.Identity.Application.Ports;

/// <summary>
/// The pages of the console that the button of a mail opens. What only the reader may know goes after the <c>#</c>,
/// which a browser sends to no server.
/// </summary>
internal interface IConsoleLinks
{
    Uri SignIn { get; }

    /// <summary>The page where somebody says they forgot their password.</summary>
    Uri ForgotPassword { get; }

    /// <summary>
    /// The page of the code of a registration, with the code already written and not which registration it is of: the
    /// console gives it to the one its own browser started. Somebody may have registered the reader's address with
    /// a password they know, and a button that said which one would open that account for them.
    /// </summary>
    Uri Activate(OneTimeCode code);

    /// <summary>
    /// The page where another password is chosen, with the code already written. It says which reset it is of, so it
    /// works on any device: whoever reads the mail chooses the password, whoever asked for it.
    /// </summary>
    Uri ChoosePassword(PasswordResetId reset, OneTimeCode code);

    /// <summary>
    /// The page that confirms another address, with the code already written. It says which change it is of; only
    /// whoever asked for it, signed in, can confirm it.
    /// </summary>
    Uri ConfirmEmail(EmailChangeId change, OneTimeCode code);
}
