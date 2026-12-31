namespace Frappe.Branches.Application.Branches;

/// <summary>One way of reaching a branch.</summary>
/// <param name="Value">What it is.</param>
/// <param name="IsInherited">Whether it is of the business, because the branch says none.</param>
internal sealed record ContactPiece(string Value, bool IsInherited)
{
    // It may be of a person.
    public override string ToString() => nameof(ContactPiece);
}
