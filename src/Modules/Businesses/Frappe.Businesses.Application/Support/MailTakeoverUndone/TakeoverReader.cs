namespace Frappe.Businesses.Application.Support.MailTakeoverUndone;

/// <summary>
/// Who reads that support undid what was done with a stolen account. None is zero: a message that does not say who sends
/// nothing, and tells nobody by mistake that an account was stolen.
/// </summary>
internal enum TakeoverReader
{
    /// <summary>Whose account it was.</summary>
    Owner = 1,

    /// <summary>Somebody who came in because of it, and is out.</summary>
    Out,

    /// <summary>Whoever had the business because of it, and stays as an owner.</summary>
    Previous,

    /// <summary>Whoever has the business by right, and keeps it.</summary>
    Primary,
}
