namespace Frappe.Platform.Persistence;

/// <summary>
/// Computes the keyed hash stored next to an encrypted personal value, so a repository can find a row by exact
/// match without decrypting: compare it with the column configured by <c>HasPersonalLookup</c>.
/// </summary>
public interface IPersonalLookup
{
    /// <summary>The hash of <paramref name="value"/> for the tenant of the current unit of work.</summary>
    byte[] Hash(string value);
}
