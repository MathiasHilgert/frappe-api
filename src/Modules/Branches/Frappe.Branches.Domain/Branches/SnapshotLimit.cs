using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Branches;

/// <summary>How many branches another module reads at once.</summary>
internal sealed record SnapshotLimit : IValueObject<int>
{
    public const int Max = 100;

    private SnapshotLimit(int value) => Value = value;

    public int Value { get; }

    public static Result<SnapshotLimit> Create(int value) =>
        value is >= 1 and <= Max
            ? new SnapshotLimit(value)
            : Error.Validation("branches.page.limit_invalid", $"A page has from 1 to {Max} branches.");
}
