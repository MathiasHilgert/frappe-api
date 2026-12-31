using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Persistence;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Infrastructure.Persistence;

/// <summary>What the database refuses by itself when two people are at the same thing at once.</summary>
internal sealed class BranchesConstraints : IConstraintErrors
{
    public const string UniqueName = "ix_branches_name";
    public const string UniqueQuestion = "ix_holiday_questions_day";

    public IReadOnlyDictionary<string, Error> Map { get; } =
        new Dictionary<string, Error>(StringComparer.Ordinal) { [UniqueName] = BranchErrors.NameTaken };
}
