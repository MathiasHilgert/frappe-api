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
    public static EntityTypeBuilder<TEntity> HasPersonalLookup<TEntity, TProperty>(
        this EntityTypeBuilder<TEntity> builder,
        Expression<Func<TEntity, TProperty>> property
    )
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(property);
        if (property.Body is not MemberExpression member)
            throw new ArgumentException("The expression must select a property.", nameof(property));

        builder.HasAnnotation(ModelConventions.LookupAnnotation + member.Member.Name, value: true);
        return builder;
    }
}
