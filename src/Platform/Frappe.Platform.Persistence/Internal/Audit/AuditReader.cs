using System.Globalization;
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

    /// <summary>The name a thing is listed with when it is written in several languages.</summary>
    private static readonly Locale NameLocale = Locale.Create("en").Value;

    public static List<AuditTarget> Read(string module, IReadOnlyList<EntityEntry> entries, EntryIndex index)
    {
        Dictionary<(IReadOnlyEntityType Root, string Id), Changed> changed = [];
        foreach (var entry in entries)
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            foreach (var (place, state) in PlacesOf(entry, index))
            {
                if (!IsRecorded(place.Root))
                    continue;

                var root = (place.Root, place.Id);
                if (!changed.TryGetValue(root, out var known))
                    changed[root] = known = new();

                known.Entry ??= place.Entry;
                known.Parts.Add(new(entry, place.Part, state));
            }
        }

        List<AuditTarget> targets = [];
        using var writer = new AuditFieldsWriter();
        foreach (var (key, (root, parts)) in changed)
        {
            var fields = FieldsOf(key.Root, parts, writer);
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
    public static bool IsRecorded(IReadOnlyEntityType entity) => AuditPlan.Of(entity).IsRecorded;

    /// <summary>A value as its column stores it, which is how every other place names it.</summary>
    public static object? Stored(IReadOnlyProperty property, object? value)
    {
        var converter = property.FindTypeMapping()?.Converter ?? property.GetValueConverter();
        return value is null || converter is null ? value : converter.ConvertToProvider(value);
    }

    /// <summary>
    /// The text of a key. One that is a moment is written as its value is, <c>2026-12-29</c>: the invariant culture would
    /// put the month first.
    /// </summary>
    public static string? KeyOf(IReadOnlyProperty property, object? value) =>
        Stored(property, value) switch
        {
            (DateOnly or TimeOnly or DateTime or DateTimeOffset or TimeSpan) and var moment => AuditFieldsWriter
                .Serialize(moment)
                .Trim('"'),
            var stored => Convert.ToString(stored, CultureInfo.InvariantCulture),
        };

    /// <summary>One field of a row that was changed without loading it; none when it is left out.</summary>
    public static string? FieldOf(IReadOnlyEntityType entity, string property, object? before, object? after)
    {
        var (name, difference) = DifferenceOf(entity, property, before, after);
        if (!IsTold(difference))
            return null;

        using var writer = new AuditFieldsWriter();
        return writer.Write([(name, null, difference)]);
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
        var items = told.Select(one => AuditFieldsWriter.Serialize(new { code = one.Key, after = one.Value }));
        if (set is { } given && FieldOf(entity, given.Property, before: null, given.Value) is { } field)
            items = items.Append(field[1..^1]);

        return $"[{string.Join(',', items)}]";
    }

    private static bool IsTold(AuditDifference difference) =>
        difference.Field.Treatment != AuditTreatment.Excluded && !difference.IsNone;

    private static (string Name, AuditDifference Difference) DifferenceOf(
        IReadOnlyEntityType entity,
        string property,
        object? before,
        object? after
    )
    {
        var field = AuditPlan
            .Of(entity)
            .Fields.Single(field =>
                field.Column.DeclaringType == entity
                && string.Equals(field.Column.Name, property, StringComparison.Ordinal)
            );
        return (field.Name, new(field, Stored(field.Column, before), Stored(field.Column, after)));
    }

    /// <summary>
    /// Where what happened to an entry is told. A part that hangs from another place now left one and came to the other: what
    /// it hangs from is no field of it, so it is told by where it is.
    /// </summary>
    private static IEnumerable<(Place Place, EntityState State)> PlacesOf(EntityEntry entry, EntryIndex index)
    {
        var isMoved =
            entry.State == EntityState.Modified
            && AuditPlan.Of(entry.Metadata).Above is { } above
            && above.Properties.Any(property => IsAnother(entry, property));
        if (isMoved && PlaceOf(entry, index, wasThere: true) is { } before)
            yield return (before, EntityState.Deleted);

        if (PlaceOf(entry, index, wasThere: entry.State == EntityState.Deleted) is { } place)
            yield return (place, isMoved ? EntityState.Added : entry.State);
    }

    private static bool IsAnother(EntityEntry entry, IReadOnlyProperty property)
    {
        var value = entry.Property((IProperty)property);
        return !Equals(value.OriginalValue, value.CurrentValue);
    }

    /// <summary>
    /// Where an entry is: in which aggregate, and which part of it, by the key of each part down to it. One whose
    /// aggregate was not loaded still says which it is, by the key it points to it with.
    /// </summary>
    private static Place? PlaceOf(EntityEntry entry, EntryIndex index, bool wasThere)
    {
        List<string>? path = null;
        var current = entry;
        var plan = AuditPlan.Of(current.Metadata);
        while (!plan.IsRoot)
        {
            if (plan.Above is not { } above)
                return null;

            if (plan.OwnKey.Count > 0)
                (path ??= []).Insert(0, Text(plan.OwnKey, ValuesOf(current, plan.OwnKey)));

            var values = wasThere
                ? [.. above.Properties.Select(property => current.Property((IProperty)property).OriginalValue)]
                : ValuesOf(current, above.Properties);
            // It hangs from nothing.
            if (Array.Exists(values, value => value is null))
                return null;

            if (index.Find(above, values) is not { } parent)
            {
                return AuditPlan.Of(above.PrincipalEntityType).IsRoot
                    ? new(above.PrincipalEntityType, IdOf(above, values), PartOf(path), null)
                    : null;
            }

            current = parent;
            plan = AuditPlan.Of(current.Metadata);
        }

        return new(current.Metadata, Text(plan.Key, ValuesOf(current, plan.Key)), PartOf(path), current);
    }

    /// <summary>The id a key points to. The tenant that goes with it says whose it is, and not which one.</summary>
    private static string IdOf(IReadOnlyForeignKey above, object?[] values)
    {
        var id = above
            .PrincipalKey.Properties.Zip(values)
            .Where(part => !string.Equals(part.First.Name, ShadowProperties.TenantId, StringComparison.Ordinal))
            .ToArray();
        return Text([.. id.Select(part => part.First)], [.. id.Select(part => part.Second)]);
    }

    private static string? PartOf(List<string>? path) => path is null ? null : string.Join('/', path);

    private static object?[] ValuesOf(EntityEntry entry, IReadOnlyList<IReadOnlyProperty> properties) =>
        [.. properties.Select(property => EntryIndex.ValueOf(entry, property))];

    private static string Text(IReadOnlyList<IReadOnlyProperty> properties, object?[] values) =>
        string.Join(',', properties.Zip(values, KeyOf));

    /// <summary>The fields that changed, as a JSON array; <see langword="null"/> when none did.</summary>
    private static string? FieldsOf(IReadOnlyEntityType root, List<Touched> parts, AuditFieldsWriter writer)
    {
        var plan = AuditPlan.Of(root);
        // A part that is replaced goes away and comes back in one save: it is one change of the same field.
        Dictionary<(string Name, string? Part), AuditDifference> changes = new(parts.Count);
        foreach (var (entry, part, state) in parts)
        {
            foreach (var field in plan.WrittenOf(entry.Metadata))
            {
                var value = entry.Property((IProperty)field.Column);
                if (state == EntityState.Modified && !value.IsModified)
                    continue;

                var before = state == EntityState.Added ? null : Stored(field.Column, value.OriginalValue);
                var after = state == EntityState.Deleted ? null : Stored(field.Column, value.CurrentValue);
                var known = changes.GetValueOrDefault((field.Name, part));
                changes[(field.Name, part)] = new(field, known?.Before ?? before, after ?? known?.After);
            }
        }

        var told = changes.Where(change => !change.Value.IsNone).ToArray();
        return told.Length == 0
            ? null
            : writer.Write(told.Select(change => (change.Key.Name, change.Key.Part, change.Value)));
    }

    private static string? NameOf(EntityEntry root)
    {
        if (AuditPlan.Of(root.Metadata).Name is not { } column)
            return null;

        var name = EntryIndex.ValueOf(root, column) switch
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
    /// <param name="Root">The type of the aggregate.</param>
    /// <param name="Id">Its id.</param>
    /// <param name="Part">Which part; none for the aggregate itself, or a part there is only one of.</param>
    /// <param name="Entry">The aggregate; none when it was not loaded.</param>
    private sealed record Place(IReadOnlyEntityType Root, string Id, string? Part, EntityEntry? Entry);

    /// <summary>An aggregate that something of it changed, and what.</summary>
    private sealed class Changed
    {
        public EntityEntry? Entry { get; set; }

        public List<Touched> Parts { get; } = [];

        public void Deconstruct(out EntityEntry? entry, out List<Touched> parts) => (entry, parts) = (Entry, Parts);
    }

    /// <summary>Something of an aggregate that is created, changed or deleted there.</summary>
    private sealed record Touched(EntityEntry Entry, string? Part, EntityState State);
}
