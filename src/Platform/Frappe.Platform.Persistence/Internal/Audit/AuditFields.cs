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
    public const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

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
        typeof(TranslatedText),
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
    public static IEnumerable<AuditField> Of(IReadOnlyEntityType entity) =>
        Of(entity, string.Empty, place: null, above: null);

    /// <summary>What is written of one property.</summary>
    public static AuditTreatment TreatmentOf(PropertyInfo property)
    {
        var single = SingleOf(property);
        if (MarkOf(property, single) is { } mark)
            return mark.Treatment;

        if (single.IsDefined(typeof(PersonalAttribute)))
            return AuditTreatment.Personal;

        // Whoever writes a value object decides whether it is personal or secret, and the reviewed list shows it.
        return IsPlain(single) || property.IsDefined(typeof(AuditableAttribute))
            ? AuditTreatment.Kept
            : AuditTreatment.Hidden;
    }

    /// <summary>Whether what it leads to lives and dies with the aggregate, owned or in a table of its own.</summary>
    public static bool IsPart(IReadOnlyNavigation navigation) =>
        !navigation.IsOnDependent && !typeof(IAggregateRoot).IsAssignableFrom(navigation.TargetEntityType.ClrType);

    /// <summary>What somebody wrote of a property, or of its type: that it is left out, or that it is a secret.</summary>
    private static (AuditTreatment Treatment, string? Reason)? MarkOf(PropertyInfo property, Type single)
    {
        var excluded = property.GetCustomAttribute<NotAuditedAttribute>()
            ?? single.GetCustomAttribute<NotAuditedAttribute>();
        if (excluded is not null)
            return (AuditTreatment.Excluded, excluded.Reason);

        return property.IsDefined(typeof(SecretAttribute)) || single.IsDefined(typeof(SecretAttribute))
            ? (AuditTreatment.Secret, null)
            : null;
    }

    private static IEnumerable<AuditField> Of(
        IReadOnlyEntityType entity,
        string prefix,
        IReadOnlyForeignKey? place,
        (AuditTreatment Treatment, string? Reason)? above
    )
    {
        if (entity.GetComplexProperties().Any())
        {
            throw new InvalidOperationException(
                $"{entity.ClrType.Name} has a complex property, which the audit does not read. Own it instead."
            );
        }

        var mapped = entity
            .GetProperties()
            // The key of the aggregate is what the entry is about, and what a part hangs from is its place in it.
            .Where(property => place is null ? !property.IsPrimaryKey() : !place.Properties.Contains(property))
            .Where(property => !property.IsShadowProperty())
            .Select(column =>
                (
                    Property: column.PropertyInfo
                        ?? throw new InvalidOperationException(
                            $"{entity.ClrType.Name}.{column.Name} is a column with no property: the audit cannot say what it is. Give it one."
                        ),
                    Column: column
                )
            )
            .Where(field => place is not null || !IsVersion(field.Property));
        // A personal property is not in the model. Its ciphertext is, and it is written again only when the value changes.
        var personal = PersonalProperty
            .Of(entity.ClrType)
            .Select(property =>
                (property.Property, Column: entity.FindProperty(ShadowProperties.Protected(property.Name))!)
            );
        foreach (var (property, column) in mapped.Concat(personal))
        {
            // What is said of a whole part holds for each thing in it.
            var mark = above ?? MarkOf(property, SingleOf(property));
            if (
                place is not null
                && column.IsPrimaryKey()
                && (mark?.Treatment ?? TreatmentOf(property)) != AuditTreatment.Kept
            )
            {
                throw new InvalidOperationException(
                    $"{entity.ClrType.Name}.{property.Name} tells one part from another, so the audit writes it, and it may not be shown. Give it a value object, or [Auditable]."
                );
            }

            yield return new(
                prefix + Naming.SnakeCase(property.Name),
                mark?.Treatment ?? TreatmentOf(property),
                column,
                mark?.Reason
            );
        }

        foreach (var part in entity.GetNavigations().Where(IsPart))
        {
            var mark = above
                ?? (part.PropertyInfo is { } property ? MarkOf(property, part.TargetEntityType.ClrType) : null);
            var name = prefix + Naming.SnakeCase(part.Name) + ".";
            foreach (var field in Of(part.TargetEntityType, name, part.ForeignKey, mark))
                yield return field;
        }
    }

    private static bool IsPlain(Type type) =>
        type.IsEnum || Plain.Contains(type) || ValueObjectConventions.ValueTypeOf(type) is not null;

    private static bool IsVersion(PropertyInfo property) =>
        string.Equals(property.Name, nameof(IAggregateRoot.Version), StringComparison.Ordinal);

    /// <summary>The type of the value, or of each one when there may be none or several.</summary>
    private static Type SingleOf(PropertyInfo property)
    {
        var type = property.PropertyType;
        return Nullable.GetUnderlyingType(type) ?? ItemOf(type) ?? type;
    }

    private static Type? ItemOf(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)
            ? type.GetGenericArguments()[0]
            : null;
}
