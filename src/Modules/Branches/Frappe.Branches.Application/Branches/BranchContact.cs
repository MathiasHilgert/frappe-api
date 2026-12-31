namespace Frappe.Branches.Application.Branches;

/// <summary>
/// How the public reaches a branch, each piece its own or the one of its business. None of a piece nobody has.
/// </summary>
/// <param name="Phone">With the code of its country.</param>
/// <param name="Whatsapp">Written as the telephone.</param>
/// <param name="Email">An address of mail.</param>
/// <param name="Website">The address of its site.</param>
/// <param name="Instagram">Its user, without the <c>@</c>, as in the other networks.</param>
/// <param name="Facebook">Its user or its page.</param>
/// <param name="Tiktok">Its user of TikTok.</param>
/// <param name="X">Its user of X.</param>
internal sealed record BranchContact(
    ContactPiece? Phone,
    ContactPiece? Whatsapp,
    ContactPiece? Email,
    ContactPiece? Website,
    ContactPiece? Instagram,
    ContactPiece? Facebook,
    ContactPiece? Tiktok,
    ContactPiece? X
)
{
    /// <summary>
    /// What it says of its business, which may change it without touching the branch. No piece holds a line break.
    /// </summary>
    internal string Inherited =>
        string.Join(
            '\n',
            new[] { Phone, Whatsapp, Email, Website, Instagram, Facebook, Tiktok, X }.Select(piece =>
                piece is { IsInherited: true } ? piece.Value : null
            )
        );
}
