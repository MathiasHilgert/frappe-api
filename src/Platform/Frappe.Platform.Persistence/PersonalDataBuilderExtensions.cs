using System.Linq.Expressions;
using Frappe.Platform.Persistence.Internal.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Platform.Persistence;

public static class PersonalDataBuilderExtensions
{
    /// <summary>
    /// Adds the keyed-hash column of a personal value object, so rows can be found by exact match. Query it with
    /// <see cref="PersonalColumns.Lookup"/> and <see cref="IPersonalLookup"/>.
    /// </summary>
    /// <typeparam name="TEntity">The entity.</typeparam>
    /// <typeparam name="TProperty">The personal value object.</typeparam>
    /// <param name="builder">The configuration of the entity.</param>
    /// <param name="property">The personal property.</param>
    /// <param name="isUnique">
    /// Whether two rows may not hold the same value: in one tenant, or in the whole platform when the table is
    /// <see cref="GlobalAccess.Private"/>.
    /// </param>
    public static EntityTypeBuilder<TEntity> HasPersonalLookup<TEntity, TProperty>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, TProperty>> property,
        bool isUnique = false
    )
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        foreach (var annotation in AnnotationsOf(property, isUnique))
            builder.HasAnnotation(annotation, value: true);

        return builder;
    }

    /// <summary>The same for a personal value object of an entity that another one owns.</summary>
    /// <typeparam name="TOwner">The entity that owns it.</typeparam>
    /// <typeparam name="TEntity">The owned entity.</typeparam>
    /// <typeparam name="TProperty">The personal value object.</typeparam>
    /// <param name="builder">The configuration of the owned entity.</param>
    /// <param name="property">The personal property.</param>
    /// <param name="isUnique">Whether two rows may not hold the same value.</param>
    public static OwnedNavigationBuilder<TOwner, TEntity> HasPersonalLookup<TOwner, TEntity, TProperty>(
        this OwnedNavigationBuilder<TOwner, TEntity> builder,
        Expression<Func<TEntity, TProperty>> property,
        bool isUnique = false
    )
        where TOwner : class
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        foreach (var annotation in AnnotationsOf(property, isUnique))
            builder.HasAnnotation(annotation, value: true);

        return builder;
    }

    private static IEnumerable<string> AnnotationsOf<TEntity, TProperty>(
        Expression<Func<TEntity, TProperty>> property,
        bool isUnique
    )
    {
        ArgumentNullException.ThrowIfNull(property);
        // A property of something the entity owns is configured where the owned entity is: by its name alone it would
        // pass for one of the owner's.
        if (property.Body is not MemberExpression { Expression: ParameterExpression } member)
            throw new ArgumentException(
                "The expression must select a property of the entity itself.",
                nameof(property)
            );

        string[] annotations =
        [
            ModelConventions.LookupAnnotation + member.Member.Name,
            ModelConventions.UniqueLookupAnnotation + member.Member.Name,
        ];
        return isUnique ? annotations : annotations.Take(1);
    }
}
