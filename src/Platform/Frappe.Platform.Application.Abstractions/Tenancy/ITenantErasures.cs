namespace Frappe.Platform.Application.Abstractions.Tenancy;

/// <summary>
/// A tenant that is erased leaves every module, and nobody can do that at once. Each part empties what is its own, in its own
/// unit of work, and answers; until all have, somebody can see who is missing. The platform empties the tables of each module
/// that carry a tenant, and nobody has to ask it: a module only takes care of what is kept anywhere else, as a part it
/// declares with <c>AddTenantPart</c>.
/// </summary>
/// <remarks>
/// It is done twice. What was on its way when the tenant was erased, a message or something repeated that the audit still had
/// to tell, may arrive later: three days after, each part does it again.
/// <para>
/// Who asks signs it with the key of the seals of the audit, and a part is told of no tenant whose erasure nobody signed:
/// writing in the database empties nobody. So it is asked, and done, in the Jobs host, the only one with that key.
/// </para>
/// </remarks>
public interface ITenantErasures
{
    /// <summary>
    /// Asks every part to empty a tenant, with the unit of work of whoever erases it: it is asked for or not with the rest.
    /// Asked again, each part does it again.
    /// </summary>
    Task AskAsync(TenantId tenant, CancellationToken cancellationToken);

    /// <summary>The tenants a part has to empty by now. At most some of them: the next time finds the rest.</summary>
    Task<IReadOnlyList<TenantId>> ListDueAsync(string part, CancellationToken cancellationToken);

    /// <summary>Says that a part keeps nothing of a tenant any more. It commits by itself.</summary>
    Task AnswerAsync(TenantId tenant, string part, CancellationToken cancellationToken);

    /// <summary>How the erasure of a tenant goes; <see langword="null"/> when nobody asked for it.</summary>
    Task<TenantErasure?> FindAsync(TenantId tenant, CancellationToken cancellationToken);
}
