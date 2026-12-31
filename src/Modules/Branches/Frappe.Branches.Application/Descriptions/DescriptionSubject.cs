using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Descriptions;

/// <summary>What tells the description of one branch from every other text of the platform.</summary>
internal static class DescriptionSubject
{
    private const string Prefix = "branches.branch.description:";

    public static string Of(BranchId branch) => $"{Prefix}{branch.Value:D}";

    /// <summary>Of which branch; none when it is a text of somebody else.</summary>
    public static BranchId? Read(string subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var isOurs = subject.StartsWith(Prefix, StringComparison.Ordinal);
        return isOurs && Guid.TryParse(subject.AsSpan(Prefix.Length), out var id) ? new BranchId(id) : null;
    }
}
