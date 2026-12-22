using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// Reads from the change tracker what a save is about to change, aggregate by aggregate: a part that changed is a change
/// of the aggregate it belongs to.
/// </summary>
internal static class AuditReader
{
    /// <summary>The longest value that is copied. A longer one says that it changed.</summary>
    public const int MaxValueBytes = 1024;

    private const int MaxNameLength = 200;
    private const string LongValue = "long";

    private static readonly ConcurrentDictionary<IReadOnlyEntityType, IReadOnlyList<AuditField>> Plans = new();

    /// <summary>The name a thing is listed with when it is written in several languages.</summary>
    private static readonly Locale NameLocale = Locale.Create("en").Value;

    public static List<AuditTarget> Read(string module, IReadOnlyList<EntityEntry> entries)
    {
        Dictionary<(IReadOnlyEntityType Root, string Id), List<EntityEntry>> changed = [];
        foreach (var entry in entries)
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            if (RootOf(entry, entries) is not { } root || !IsRecorded(root.Root))
                continue;

            if (!changed.TryGetValue(root, out var parts))
                changed[root] = parts = [];

            parts.Add(entry);
        }

        List<AuditTarget> targets = [];
        foreach (var ((type, id), parts) in changed)
        {
            var root = parts.Find(entry => entry.Metadata == type) ?? FindRoot(entries, type, id);
            var fields = FieldsOf(type, parts);
            var change = root?.State switch
            {
                EntityState.Added => AuditTarget.Created,
                EntityState.Deleted => AuditTarget.Deleted,
                _ => AuditTarget.Changed,
            };
            // Only what is left out changed, or what the platform keeps for itself: there is nothing to tell.
            if (fields is null && root?.State is not (EntityState.Added or EntityState.Deleted))
                continue;

            targets.Add(new(TypeOf(module, type), id, root is null ? null : NameOf(root), change, fields));
        }

        return targets;
    }

    /// <summary>What the audit calls a kind of thing: <c>widgets.widget</c>.</summary>
    public static string TypeOf(string module, IReadOnlyEntityType entity) =>
        $"{module}.{Naming.SnakeCase(entity.ClrType.Name)}";

    /// <summary>Whether the audit writes anything of an aggregate.</summary>
    public static bool IsRecorded(IReadOnlyEntityType entity) =>
        AuditFields.IsAudited(entity) && AuditFields.WhyExcluded(entity) is null;

    /// <summary>A value as its column stores it, which is how every other place names it.</summary>
    public static object? Stored(IReadOnlyProperty property, object? value)
    {
        var converter = property.FindTypeMapping()?.Converter ?? property.GetValueConverter();
        return value is null || converter is null ? value : converter.ConvertToProvider(value);
    }

    /// <summary>One field with a new value, for what changes rows without loading them; none when it is left out.</summary>
    public static string? FieldOf(IReadOnlyEntityType entity, string property, object? value)
    {
        var field = PlanOf(entity)
            .Single(field =>
                field.Column.DeclaringType == entity
                && string.Equals(field.Column.Name, property, StringComparison.Ordinal)
            );
        return field.Treatment == AuditTreatment.Excluded
            ? null
            : Write([(field.Name, null, new(field, Before: null, Stored(field.Column, value)))]);
    }

    /// <summary>How many things were touched, when they are too many to name.</summary>
    public static string CountOf(int count) =>
        string.Create(CultureInfo.InvariantCulture, $$"""[{"code":"count","after":{{count}}}]""");

    private static IReadOnlyList<AuditField> PlanOf(IReadOnlyEntityType root) =>
        Plans.GetOrAdd(root, static type => [.. AuditFields.Of(type)]);

    private static EntityEntry? FindRoot(IEnumerable<EntityEntry> entries, IReadOnlyEntityType type, string id) =>
        entries.FirstOrDefault(entry =>
            entry.Metadata == type && string.Equals(KeyOf(entry, place: null), id, StringComparison.Ordinal)
        );

    /// <summary>
    /// The aggregate an entry is or belongs to. One whose aggregate was not loaded still says which it is, by the key it
    /// points to it with.
    /// </summary>
    private static (IReadOnlyEntityType Root, string Id)? RootOf(EntityEntry entry, IReadOnlyList<EntityEntry> entries)
    {
        var current = entry;
        while (current.Entity is not IAggregateRoot)
        {
            if (PlaceOf(current.Metadata) is not { } place)
                return null;

            var key = place.Properties.Select(property => Value(current, property)).ToArray();
            var above = entries.FirstOrDefault(candidate =>
                candidate.Metadata == place.PrincipalEntityType
                && place.PrincipalKey.Properties.Select(property => Value(candidate, property)).SequenceEqual(key)
            );
            if (above is null)
            {
                return typeof(IAggregateRoot).IsAssignableFrom(place.PrincipalEntityType.ClrType)
                    ? (place.PrincipalEntityType, Text(place.PrincipalKey.Properties, key))
                    : null;
            }

            current = above;
        }

        return (current.Metadata, KeyOf(current, place: null)!);
    }

    /// <summary>What a part hangs from; none for what is no part of anything.</summary>
    private static IReadOnlyForeignKey? PlaceOf(IReadOnlyEntityType entity) =>
        entity
            .GetForeignKeys()
            .FirstOrDefault(key => key.PrincipalToDependent is { } navigation && AuditFields.IsPart(navigation));

    // The key of a row that is going away may be blank already.
    private static object? Value(EntityEntry entry, IReadOnlyProperty property)
    {
        var value = entry.Property(property.Name);
        return entry.State == EntityState.Deleted ? value.OriginalValue : value.CurrentValue;
    }

    /// <summary>The key of an entry, without what only says where it hangs from.</summary>
    private static string? KeyOf(EntityEntry entry, IReadOnlyForeignKey? place)
    {
        var own = entry
            .Metadata.FindPrimaryKey()!
            .Properties.Where(property => place?.Properties.Contains(property) is not true)
            .ToArray();
        return own.Length == 0 ? null : Text(own, [.. own.Select(property => Value(entry, property))]);
    }

    private static string Text(IReadOnlyList<IReadOnlyProperty> properties, object?[] values) =>
        string.Join(
            ',',
            properties.Zip(values, (property, value) =>
                Convert.ToString(Stored(property, value), CultureInfo.InvariantCulture)
            )
        );

    /// <summary>The fields that changed, as a JSON array; <see langword="null"/> when none did.</summary>
    private static string? FieldsOf(IReadOnlyEntityType root, IEnumerable<EntityEntry> parts)
    {
        var plan = PlanOf(root);
        // A part that is replaced goes away and comes back in one save: it is one change of the same field.
        Dictionary<(string Name, string? Part), Difference> changes = [];
        foreach (var entry in parts)
        {
            var part = entry.Metadata == root ? null : KeyOf(entry, PlaceOf(entry.Metadata));
            foreach (var field in plan.Where(field => field.Column.DeclaringType == entry.Metadata))
            {
                if (field.Treatment == AuditTreatment.Excluded)
                    continue;

                var value = entry.Property(field.Column.Name);
                if (entry.State == EntityState.Modified && !value.IsModified)
                    continue;

                var before = entry.State == EntityState.Added ? null : Stored(field.Column, value.OriginalValue);
                var after = entry.State == EntityState.Deleted ? null : Stored(field.Column, value.CurrentValue);
                var known = changes.GetValueOrDefault((field.Name, part));
                changes[(field.Name, part)] = new(field, known?.Before ?? before, after ?? known?.After);
            }
        }

        var told = changes.Where(change => !change.Value.IsNone).ToArray();
        return told.Length == 0 ? null : Write(told.Select(change => (change.Key.Name, change.Key.Part, change.Value)));
    }

    private static string Write(IEnumerable<(string Name, string? Part, Difference Difference)> changes)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartArray();
            foreach (var (name, part, difference) in changes)
            {
                json.WriteStartObject();
                json.WriteString("code", name);
                if (part is not null)
                    json.WriteString("part", part);

                WriteValues(json, difference);
                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteValues(Utf8JsonWriter json, Difference difference)
    {
        if (difference.Field.Treatment != AuditTreatment.Kept)
        {
            json.WriteString("hidden", Naming.SnakeCase(difference.Field.Treatment.ToString()));
            return;
        }

        var before = Json(difference.Field.Column, difference.Before);
        var after = Json(difference.Field.Column, difference.After);
        if (before?.Length > MaxValueBytes || after?.Length > MaxValueBytes)
        {
            json.WriteString("hidden", LongValue);
            return;
        }

        if (before is not null)
        {
            json.WritePropertyName("before");
            json.WriteRawValue(before);
        }

        if (after is not null)
        {
            json.WritePropertyName("after");
            json.WriteRawValue(after);
        }
    }

    private static byte[]? Json(IReadOnlyProperty column, object? stored) =>
        stored switch
        {
            null => null,
            // A text in several languages is stored as JSON already.
            string text when column.ClrType == typeof(LocalizedText) => Encoding.UTF8.GetBytes(text),
            _ => JsonSerializer.SerializeToUtf8Bytes(stored, stored.GetType()),
        };

    private static string? NameOf(EntityEntry root)
    {
        var property = Array.Find(root.Metadata.ClrType.GetProperties(AuditFields.Members), one =>
            one.IsDefined(typeof(AuditNameAttribute), inherit: false)
        ) ?? root.Metadata.ClrType.GetProperty("Name", AuditFields.Members);
        if (
            property is null
            || AuditFields.TreatmentOf(property) != AuditTreatment.Kept
            || root.Metadata.FindProperty(property.Name) is not { } column
        )
            return null;

        var name = Value(root, column) switch
        {
            LocalizedText text => text.For(NameLocale),
            var value => Stored(column, value) as string,
        };
        return name?.Length > MaxNameLength ? name[..MaxNameLength] : name;
    }

    /// <summary>A field before and after, as its column stores it.</summary>
    private sealed record Difference(AuditField Field, object? Before, object? After)
    {
        public bool IsNone =>
            (Before, After) switch
            {
                (byte[] before, byte[] after) => before.AsSpan().SequenceEqual(after),
                _ => Equals(Before, After),
            };
    }
}
