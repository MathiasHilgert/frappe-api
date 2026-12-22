using System.Reflection;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Conventions;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// What the audit writes of each field, worked out from its type. The doubt falls on the safe side: a value is kept only
/// when its type says what it is, so a plain text or some bytes are hidden until somebody gives them a value object.
/// </summary>
internal static class AuditFields
{
    private static readonly HashSet<Type> Plain =
    [
        typeof(bool),
        typeof(byte),
        typeof(short),
        typeof(int),
        typeof(long),
        typeof(decimal),
        typeof(double),
        typeof(Guid),
        typeof(DateOnly),
        typeof(TimeOnly),
        typeof(DateTimeOffset),
        typeof(TimeSpan),
        typeof(LocalizedText),
    ];

    /// <summary>Whether the audit records an entity on its own: what an aggregate owns is part of it.</summary>
    public static bool IsAudited(IReadOnlyEntityType entity) =>
        typeof(IAggregateRoot).IsAssignableFrom(entity.ClrType)
        // Only the Migrator writes these, from a file somebody reviewed.
        && entity.GetGlobalAccess() is not GlobalAccess.ReadOnly;

    /// <summary>Why a whole aggregate is left out; <see langword="null"/> when it is not.</summary>
    public static string? WhyExcluded(IReadOnlyEntityType entity) =>
        entity.ClrType.GetCustomAttribute<NotAuditedAttribute>()?.Reason;

    /// <summary>The fields of an aggregate and of everything that is part of it.</summary>
    public static IEnumerable<AuditField> Of(IReadOnlyEntityType entity) => Of(entity, string.Empty, place: null);

    /// <summary>What is written of one property.</summary>
    public static AuditTreatment TreatmentOf(PropertyInfo property)
    {
        var type = property.PropertyType;
        var single = Nullable.GetUnderlyingType(type) ?? ItemOf(type) ?? type;
        if (property.IsDefined(typeof(NotAuditedAttribute)))
            return AuditTreatment.Excluded;

        if (property.IsDefined(typeof(SecretAttribute)) || single.IsDefined(typeof(SecretAttribute)))
            return AuditTreatment.Secret;

        if (single.IsDefined(typeof(PersonalAttribute)))
            return AuditTreatment.Personal;

        // Whoever writes a value object decides whether it is personal or secret, and the reviewed list shows it.
        return single.IsEnum || Plain.Contains(single) || ValueObjectConventions.ValueTypeOf(single) is not null
            ? AuditTreatment.Kept
            : AuditTreatment.Hidden;
    }

    private static IEnumerable<AuditField> Of(IReadOnlyEntityType entity, string prefix, IReadOnlyForeignKey? place)
    {
        var mapped = entity
            .GetProperties()
            // The key of the aggregate is what the entry is about, and what a part hangs from is its place in it.
            .Where(property => place is null ? !property.IsPrimaryKey() : !place.Properties.Contains(property))
            .Select(property => property.PropertyInfo)
            .OfType<PropertyInfo>()
            .Where(property => !IsVersion(property));
        // A personal property is not in the model: only its ciphertext and its lookup are, and neither is a field.
        var personal = PersonalProperty.Of(entity.ClrType).Select(property => property.Property);
        foreach (var property in mapped.Concat(personal))
        {
            yield return new(
                prefix + Naming.SnakeCase(property.Name),
                TreatmentOf(property),
                property.GetCustomAttribute<NotAuditedAttribute>()?.Reason
            );
        }

        foreach (var part in entity.GetNavigations().Where(IsPart))
        {
            foreach (
                var field in Of(part.TargetEntityType, prefix + Naming.SnakeCase(part.Name) + ".", part.ForeignKey)
            )
                yield return field;
        }
    }

    /// <summary>Whether what it leads to lives and dies with the aggregate, owned or in a table of its own.</summary>
    private static bool IsPart(IReadOnlyNavigation navigation) =>
        !navigation.IsOnDependent && !typeof(IAggregateRoot).IsAssignableFrom(navigation.TargetEntityType.ClrType);

    private static bool IsVersion(PropertyInfo property) =>
        string.Equals(property.Name, nameof(IAggregateRoot.Version), StringComparison.Ordinal);

    private static Type? ItemOf(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)
            ? type.GetGenericArguments()[0]
            : null;
}
