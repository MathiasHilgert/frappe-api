using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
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

    /// <summary>Nothing of it reaches a page as it is, so a letter is written as a letter. A number may be none.</summary>
    private static readonly JsonSerializerOptions Written = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    /// <summary>The name a thing is listed with when it is written in several languages.</summary>
    private static readonly Locale NameLocale = Locale.Create("en").Value;

    public static List<AuditTarget> Read(string module, IReadOnlyList<EntityEntry> entries)
    {
        var index = new Lazy<Dictionary<(IReadOnlyEntityType Type, string Key), EntityEntry>>(() => Index(entries));
        Dictionary<(IReadOnlyEntityType Root, string Id), List<Touched>> changed = [];
        foreach (var entry in entries)
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            foreach (var (place, state) in PlacesOf(entry, index))
            {
                if (!IsRecorded(place.Root))
                    continue;

                var root = (place.Root, place.Id);
                if (!changed.TryGetValue(root, out var parts))
                    changed[root] = parts = [];

                parts.Add(new(entry, place.Part, state));
            }
        }

        List<AuditTarget> targets = [];
        foreach (var (key, parts) in changed)
        {
            var root = index.Value.GetValueOrDefault(key);
            var fields = FieldsOf(key.Root, parts);
            // Only what is left out changed, or what the platform keeps for itself: there is nothing to tell.
            if (fields is null && root?.State is not (EntityState.Added or EntityState.Deleted))
                continue;

            var change = root?.State switch
            {
                EntityState.Added => AuditTarget.Created,
                EntityState.Deleted => AuditTarget.Deleted,
                _ => AuditTarget.Changed,
            };
            targets.Add(new(TypeOf(module, key.Root), key.Id, root is null ? null : NameOf(root), change, fields));
        }

        return targets;
    }

    /// <summary>What the audit calls a kind of thing: <c>widgets.widget</c>.</summary>
    public static string TypeOf(string module, IReadOnlyEntityType entity) =>
        AuditActions.TypeNameOf(module, entity.ClrType.Name);

    /// <summary>Whether the audit writes anything of an aggregate.</summary>
    public static bool IsRecorded(IReadOnlyEntityType entity) =>
        AuditFields.IsAudited(entity) && AuditFields.WhyExcluded(entity) is null;

    /// <summary>A value as its column stores it, which is how every other place names it.</summary>
    public static object? Stored(IReadOnlyProperty property, object? value)
    {
        var converter = property.FindTypeMapping()?.Converter ?? property.GetValueConverter();
        return value is null || converter is null ? value : converter.ConvertToProvider(value);
    }

    /// <summary>One field of a row that was changed without loading it; none when it is left out.</summary>
    public static string? FieldOf(IReadOnlyEntityType entity, string property, object? before, object? after)
    {
        var (name, difference) = DifferenceOf(entity, property, before, after);
        return IsTold(difference) ? Write([(name, null, difference)]) : null;
    }

    /// <summary>Whether <see cref="FieldOf"/> says anything.</summary>
    public static bool IsTold(IReadOnlyEntityType entity, string property, object? before, object? after) =>
        IsTold(DifferenceOf(entity, property, before, after).Difference);

    /// <summary>Rows that are too many to name: how many, which ones as whoever wrote it says, and what they got.</summary>
    public static string CountOf(
        IReadOnlyEntityType entity,
        int count,
        string which,
        (string Property, object? Value)? set
    )
    {
        var told = new Dictionary<string, object?>(StringComparer.Ordinal) { ["count"] = count, ["which"] = which };
        var items = told.Select(one => JsonSerializer.Serialize(new { code = one.Key, after = one.Value }, Written));
        if (set is { } given && FieldOf(entity, given.Property, before: null, given.Value) is { } field)
            items = items.Append(field[1..^1]);

        return $"[{string.Join(',', items)}]";
    }

    private static bool IsTold(Difference difference) =>
        difference.Field.Treatment != AuditTreatment.Excluded && !difference.IsNone;

    private static (string Name, Difference Difference) DifferenceOf(
        IReadOnlyEntityType entity,
        string property,
        object? before,
        object? after
    )
    {
        var field = PlanOf(entity)
            .Single(field =>
                field.Column.DeclaringType == entity
                && string.Equals(field.Column.Name, property, StringComparison.Ordinal)
            );
        return (field.Name, new(field, Stored(field.Column, before), Stored(field.Column, after)));
    }

    private static IReadOnlyList<AuditField> PlanOf(IReadOnlyEntityType root) =>
        Plans.GetOrAdd(root, static type => [.. AuditFields.Of(type)]);

    private static Dictionary<(IReadOnlyEntityType Type, string Key), EntityEntry> Index(
        IReadOnlyList<EntityEntry> entries
    )
    {
        Dictionary<(IReadOnlyEntityType Type, string Key), EntityEntry> index = [];
        foreach (var entry in entries)
        {
            var key = entry.Metadata.FindPrimaryKey()!.Properties;
            // One that is replaced is there twice, going and coming: both hang from the same place.
            index.TryAdd((entry.Metadata, Text(key, [.. key.Select(property => Value(entry, property))])), entry);
        }

        return index;
    }

    /// <summary>
    /// Where what happened to an entry is told. A part that hangs from another place now left one and came to the other: what
    /// it hangs from is no field of it, so it is told by where it is.
    /// </summary>
    private static IEnumerable<(Place Place, EntityState State)> PlacesOf(
        EntityEntry entry,
        Lazy<Dictionary<(IReadOnlyEntityType Type, string Key), EntityEntry>> index
    )
    {
        var isMoved =
            entry.State == EntityState.Modified
            && AboveOf(entry.Metadata) is { } above
            && above.Properties.Any(property => IsAnother(entry, property));
        if (isMoved && PlaceOf(entry, index, wasThere: true) is { } before)
            yield return (before, EntityState.Deleted);

        if (PlaceOf(entry, index, wasThere: entry.State == EntityState.Deleted) is { } place)
            yield return (place, isMoved ? EntityState.Added : entry.State);
    }

    private static bool IsAnother(EntityEntry entry, IReadOnlyProperty property)
    {
        var value = entry.Property(property.Name);
        return !Equals(value.OriginalValue, value.CurrentValue);
    }

    /// <summary>
    /// Where an entry is: in which aggregate, and which part of it, by the key of each part down to it. One whose
    /// aggregate was not loaded still says which it is, by the key it points to it with.
    /// </summary>
    private static Place? PlaceOf(
        EntityEntry entry,
        Lazy<Dictionary<(IReadOnlyEntityType Type, string Key), EntityEntry>> index,
        bool wasThere
    )
    {
        List<string> path = [];
        var current = entry;
        while (current.Entity is not IAggregateRoot)
        {
            if (AboveOf(current.Metadata) is not { } above)
                return null;

            if (OwnKeyOf(current, above) is { } own)
                path.Insert(0, own);

            object?[] values =
            [
                .. above.Properties.Select(property =>
                    wasThere ? current.Property(property.Name).OriginalValue : Value(current, property)
                ),
            ];
            // It hangs from nothing.
            if (Array.Exists(values, value => value is null))
                return null;

            var key = Text(above.PrincipalKey.Properties, values);
            if (!index.Value.TryGetValue((above.PrincipalEntityType, key), out var parent))
            {
                return typeof(IAggregateRoot).IsAssignableFrom(above.PrincipalEntityType.ClrType)
                    ? new(above.PrincipalEntityType, key, PartOf(path))
                    : null;
            }

            current = parent;
        }

        var id = current.Metadata.FindPrimaryKey()!.Properties;
        return new(current.Metadata, Text(id, [.. id.Select(property => Value(current, property))]), PartOf(path));
    }

    private static string? PartOf(List<string> path) => path.Count == 0 ? null : string.Join('/', path);

    /// <summary>What a part hangs from; none for what is no part of anything.</summary>
    private static IReadOnlyForeignKey? AboveOf(IReadOnlyEntityType entity) =>
        entity
            .GetForeignKeys()
            .FirstOrDefault(key => key.PrincipalToDependent is { } navigation && AuditFields.IsPart(navigation));

    // The key of a row that is going away may be blank already.
    private static object? Value(EntityEntry entry, IReadOnlyProperty property)
    {
        var value = entry.Property(property.Name);
        return entry.State == EntityState.Deleted ? value.OriginalValue : value.CurrentValue;
    }

    /// <summary>What tells a part from the others in the same place; none when there is only one.</summary>
    private static string? OwnKeyOf(EntityEntry entry, IReadOnlyForeignKey above)
    {
        var own = entry
            .Metadata.FindPrimaryKey()!
            .Properties.Where(property => !above.Properties.Contains(property))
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
    private static string? FieldsOf(IReadOnlyEntityType root, IEnumerable<Touched> parts)
    {
        var plan = PlanOf(root);
        // A part that is replaced goes away and comes back in one save: it is one change of the same field.
        Dictionary<(string Name, string? Part), Difference> changes = [];
        foreach (var (entry, part, state) in parts)
        {
            foreach (var field in plan.Where(field => field.Column.DeclaringType == entry.Metadata))
            {
                if (field.Treatment == AuditTreatment.Excluded)
                    continue;

                var value = entry.Property(field.Column.Name);
                if (state == EntityState.Modified && !value.IsModified)
                    continue;

                var before = state == EntityState.Added ? null : Stored(field.Column, value.OriginalValue);
                var after = state == EntityState.Deleted ? null : Stored(field.Column, value.CurrentValue);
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
        using (var json = new Utf8JsonWriter(stream, new() { Encoder = Written.Encoder }))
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
            // A text in several languages is stored as JSON already, with every letter that is not English escaped.
            string text when column.ClrType == typeof(LocalizedText) || column.ClrType == typeof(TranslatedText) =>
                JsonSerializer.SerializeToUtf8Bytes(JsonSerializer.Deserialize<JsonElement>(text), Written),
            _ => JsonSerializer.SerializeToUtf8Bytes(stored, stored.GetType(), Written),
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
            TranslatedText text => text.For(NameLocale),
            var value => Stored(column, value) as string,
        };
        if (name is null || name.Length <= MaxNameLength)
            return name;

        // Half a character is no text, and PostgreSQL takes none.
        return name[..(char.IsHighSurrogate(name[MaxNameLength - 1]) ? MaxNameLength - 1 : MaxNameLength)];
    }

    /// <summary>In which aggregate, and which part of it.</summary>
    private sealed record Place(IReadOnlyEntityType Root, string Id, string? Part);

    /// <summary>Something of an aggregate that is created, changed or deleted there.</summary>
    private sealed record Touched(EntityEntry Entry, string? Part, EntityState State);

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
