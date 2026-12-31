using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Options;

/// <summary>
/// Something to choose from a list of ours. Everybody reads the same ones, and only their reviewed file changes them.
/// </summary>
/// <typeparam name="TCode">The code of the list.</typeparam>
internal abstract class Option<TCode>(TCode id, LocalizedText name, int position) : Entity<TCode>(id)
    where TCode : struct, IEquatable<TCode>
{
    public LocalizedText Name { get; private set; } = name;

    /// <summary>Its place in the file, which is the order people choose from.</summary>
    public int Position { get; private set; } = position;

    /// <summary>No longer offered. It is never deleted: a branch that has it still shows its name.</summary>
    public bool IsRetired { get; private set; }

    public void Retire() => IsRetired = true;

    /// <summary>Takes what the file says now, also when it had left it.</summary>
    protected void Offer(LocalizedText name, int position)
    {
        Name = name;
        Position = position;
        IsRetired = false;
    }
}
