using Frappe.Branches.Application.Branches;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Application.Mails;

/// <summary>Whom a mail about a branch goes to, and what it says.</summary>
/// <param name="To">Who reads it.</param>
/// <param name="By">Who did what it tells, who may be the same.</param>
/// <param name="Locale">The language of whoever reads it.</param>
/// <param name="Stored">The branch as it is now.</param>
/// <param name="BusinessName">What its business is called.</param>
/// <param name="Logo">The logo of its business, in PNG, if it has one.</param>
internal sealed record MailedBranch(
    IdentityPerson To,
    IdentityPerson By,
    Locale Locale,
    StoredBranch Stored,
    string BusinessName,
    byte[]? Logo
)
{
    /// <summary>Whether whoever reads it is who did it.</summary>
    public bool IsTheirs => To.Id == By.Id;

    /// <summary>What the branch is called, as text and never as a link.</summary>
    public string Name => Unlinked.Of(Stored.Branch.Name.Value);

    /// <summary>What whoever did it is called, whole.</summary>
    public string Who => Unlinked.Of(By.FamilyName is { } family ? $"{By.GivenName} {family}" : By.GivenName);

    /// <summary>It names people, so none of it is for a log.</summary>
    public override string ToString() => nameof(MailedBranch);
}
