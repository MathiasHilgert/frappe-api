using System.Collections.Concurrent;
using Frappe.Platform.Persistence.Internal.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// Finds, among the entries of a save, the one a part hangs from. They are read once however many parts ask, and only
/// those that something hangs from are kept.
/// </summary>
internal sealed class EntryIndex(IReadOnlyList<EntityEntry> entries)
{
    private static readonly ConcurrentDictionary<IEntityType, IReadOnlyList<IKey>> KeysOfTypes = new();

    private Dictionary<(IReadOnlyKey Key, object Values), EntityEntry>? _principals;

    /// <summary>The value an entry has, or had: the key of a row that is going away may be blank already.</summary>
    public static object? ValueOf(EntityEntry entry, IReadOnlyProperty property)
    {
        var value = entry.Property((IProperty)property);
        return entry.State == EntityState.Deleted ? value.OriginalValue : value.CurrentValue;
    }

    /// <summary>The first entry with these values in the key that <paramref name="above"/> points to; none when it is not there.</summary>
    public EntityEntry? Find(IReadOnlyForeignKey above, object?[] values) =>
        (_principals ??= Read()).GetValueOrDefault((above.PrincipalKey, Of(values)));

    private static object Of(object?[] values) => values is [{ } only] ? only : new Several(values);

    /// <summary>The keys of a type that a part of it points to.</summary>
    private static IReadOnlyList<IKey> KeysOf(IEntityType entity) =>
        KeysOfTypes.GetOrAdd(entity, static type =>
            [
                .. type.GetReferencingForeignKeys()
                    .Where(key => key.PrincipalEntityType == type)
                    .Where(key =>
                        key.IsOwnership || (key.PrincipalToDependent is { } parts && AuditFields.IsPart(parts))
                    )
                    .Select(key => key.PrincipalKey)
                    .Distinct(),
            ]
        );

    private Dictionary<(IReadOnlyKey Key, object Values), EntityEntry> Read()
    {
        Dictionary<(IReadOnlyKey Key, object Values), EntityEntry> principals = [];
        foreach (var entry in entries)
        {
            foreach (var key in KeysOf(entry.Metadata))
            {
                // One that is replaced is there twice, going and coming: both hang from the same place.
                principals.TryAdd((key, Of([.. key.Properties.Select(property => ValueOf(entry, property))])), entry);
            }
        }

        return principals;
    }

    /// <summary>A key of several columns, equal to another with the same values.</summary>
    private sealed class Several(object?[] values) : IEquatable<Several>
    {
        private readonly object?[] _values = values;

        public bool Equals(Several? other) => other is not null && _values.AsSpan().SequenceEqual(other._values);

        public override bool Equals(object? obj) => Equals(obj as Several);

        public override int GetHashCode()
        {
            var hash = default(HashCode);
            foreach (var value in _values)
                hash.Add(value);

            return hash.ToHashCode();
        }
    }
}
