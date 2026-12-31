namespace Frappe.Branches.Domain.Branches;

/// <summary>What a branch has of what it needs to be put in service.</summary>
/// <param name="HasStops">Whether its type goes from one place to another.</param>
/// <param name="HasAddress">Whether it has an address.</param>
/// <param name="OpensSometime">Whether it has hours on some day; for a food truck, a stop ahead.</param>
/// <param name="HasContact">Whether the public reaches it, by its own contact or by the one of its business.</param>
/// <param name="ServesSomehow">Whether it offers any way of serving.</param>
internal sealed record Readiness(
    bool HasStops,
    bool HasAddress,
    bool OpensSometime,
    bool HasContact,
    bool ServesSomehow
)
{
    /// <summary>All of it at once, so nobody finds out one by one.</summary>
    public IReadOnlyList<Missing> Missing
    {
        get
        {
            List<Missing> missing = [];
            if (!HasStops && !HasAddress)
                missing.Add(Branches.Missing.Address);

            if (!OpensSometime)
                missing.Add(HasStops ? Branches.Missing.Stops : Branches.Missing.Hours);

            if (!HasContact)
                missing.Add(Branches.Missing.Contact);

            if (!ServesSomehow)
                missing.Add(Branches.Missing.Offers);

            return missing;
        }
    }
}
