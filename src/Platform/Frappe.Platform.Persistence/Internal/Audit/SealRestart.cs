namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>What was known of the seals of before when somebody started again.</summary>
/// <param name="Lost">How many the database did not have, and there were copies of.</param>
/// <param name="Broken">How many of all of them did not hold.</param>
internal sealed record SealRestart(long Lost, int Broken);
