namespace Frappe.Platform.Persistence;

/// <summary>
/// Computes the keyed hash stored next to an encrypted personal value, so a repository can find a row by exact
/// match without decrypting: compare it with the column configured by <c>HasPersonalLookup</c>.
/// </summary>
public interface IPersonalLookup
{
    /// <summary>The hash of <paramref name="value"/> for the tenant of the current unit of work.</summary>
    byte[] Hash(string value);

    /// <summary>
    /// The hash of <paramref name="value"/> in a <see cref="GlobalAccess.Private"/> table: the same whichever tenant
    /// the work runs in, and different from the one of every tenant. It is the hash of the exact text: a value object
    /// that takes two ways of writing one thing as equal writes them the same way first.
    /// </summary>
    byte[] HashInNoTenant(string value);
}
