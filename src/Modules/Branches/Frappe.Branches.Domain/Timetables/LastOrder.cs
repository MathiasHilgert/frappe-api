using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Domain.Timetables;

/// <summary>How many minutes before each closing the last order is taken.</summary>
internal sealed record LastOrder : IValueObject<int>
{
    public const int MaxMinutes = 240;

    private LastOrder(int value) => Value = value;

    /// <summary>Orders are taken until it closes.</summary>
    public static LastOrder AtClosing { get; } = new(0);

    public int Value { get; }

    public static Result<LastOrder> Create(int minutes) =>
        minutes is >= 0 and <= MaxMinutes ? new LastOrder(minutes) : TimetableErrors.LastOrder;

    public static LastOrder FromStorage(int value) => new(value);
}
