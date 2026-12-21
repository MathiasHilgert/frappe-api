using Frappe.Identity.Domain.Codes;

namespace Frappe.Identity.Application.Ports;

/// <summary>
/// The pages of the console that the button of a mail opens. What only the reader may know goes after the <c>#</c>,
/// which a browser sends to no server.
/// </summary>
internal interface IConsoleLinks
{
    Uri SignIn { get; }

    /// <summary>
    /// The page of the code of a registration, with the code already written and not which registration it is of: the
    /// console gives it to the one its own browser started. Somebody may have registered the reader's address with
    /// a password they know, and a button that said which one would open that account for them.
    /// </summary>
    Uri Activate(OneTimeCode code);
}
