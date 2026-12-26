using System.Collections.Concurrent;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// What the audit needs to know of a type of entity. It comes from the model and from the marks of its members, never from
/// a row, so it is worked out once.
/// </summary>
internal sealed class AuditPlan
{
    private static readonly ConcurrentDictionary<IReadOnlyEntityType, AuditPlan> Plans = new();

    private readonly Lazy<IReadOnlyList<AuditField>> _fields;
    private readonly Lazy<ILookup<IReadOnlyTypeBase, AuditField>> _written;
    private readonly Lazy<IReadOnlyProperty?> _name;

    private AuditPlan(IReadOnlyEntityType entity)
    {
        IsRecorded = AuditFields.IsAudited(entity) && AuditFields.WhyExcluded(entity) is null;
        IsRoot = typeof(IAggregateRoot).IsAssignableFrom(entity.ClrType);
        Above = entity
            .GetForeignKeys()
            .FirstOrDefault(key => key.PrincipalToDependent is { } navigation && AuditFields.IsPart(navigation));
        Key = entity.FindPrimaryKey()?.Properties ?? [];
        OwnKey = Above is null ? Key : [.. Key.Where(property => !Above.Properties.Contains(property))];
        _fields = new(() => [.. AuditFields.Of(entity)]);
        _written = new(() =>
            Fields
                .Where(field => field.Treatment != AuditTreatment.Excluded)
                .ToLookup(field => field.Column.DeclaringType)
        );
        _name = new(() => NameOf(entity));
    }

    /// <summary>Whether the audit writes anything of it on its own.</summary>
    public bool IsRecorded { get; }

    public bool IsRoot { get; }

    /// <summary>What a part hangs from; none for what is no part of anything.</summary>
    public IReadOnlyForeignKey? Above { get; }

    public IReadOnlyList<IReadOnlyProperty> Key { get; }

    /// <summary>What tells a part from the others in the same place; nothing when there is only one.</summary>
    public IReadOnlyList<IReadOnlyProperty> OwnKey { get; }

    /// <summary>The fields of an aggregate and of everything that is part of it.</summary>
    public IReadOnlyList<AuditField> Fields => _fields.Value;

    /// <summary>The column a thing is called by, when the audit may write it.</summary>
    public IReadOnlyProperty? Name => _name.Value;

    public static AuditPlan Of(IReadOnlyEntityType entity) => Plans.GetOrAdd(entity, static type => new(type));

    /// <summary>The fields of one type in an aggregate, without those left out.</summary>
    public IEnumerable<AuditField> WrittenOf(IReadOnlyEntityType part) => _written.Value[part];

    private static IReadOnlyProperty? NameOf(IReadOnlyEntityType entity)
    {
        var property = Array.Find(entity.ClrType.GetProperties(AuditFields.Members), one =>
            one.IsDefined(typeof(AuditNameAttribute), inherit: false)
        ) ?? entity.ClrType.GetProperty("Name", AuditFields.Members);
        return property is not null && AuditFields.TreatmentOf(property) == AuditTreatment.Kept
            ? entity.FindProperty(property.Name)
            : null;
    }
}
