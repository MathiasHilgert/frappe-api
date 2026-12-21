using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Frappe.Platform.Persistence;

public static class GlobalTableExtensions
{
    private const string Annotation = "Frappe:GlobalAccess";

    /// <summary>
    /// Declares that the rows belong to no tenant, and row-level security does not apply. Every business reads the
    /// same ones, unless they are <see cref="GlobalAccess.Private"/>. A table that does not say it belongs to the
    /// tenant of the unit of work.
    /// </summary>
    public static EntityTypeBuilder<TEntity> IsGlobal<TEntity>(
        this EntityTypeBuilder<TEntity> builder,
        GlobalAccess access
    )
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(builder);

        // The migrations snapshot writes annotations as literals, and an enum is not one.
        builder.HasAnnotation(Annotation, access.ToString());
        return builder;
    }

    /// <summary>
    /// What the application may do with a global entity, or <see langword="null"/> when it belongs to a tenant. An
    /// owned entity is what its owner is.
    /// </summary>
    public static GlobalAccess? GetGlobalAccess(this IReadOnlyEntityType entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var owner = entity;
        while (owner.FindOwnership() is { } ownership)
            owner = ownership.PrincipalEntityType;

        return owner.FindAnnotation(Annotation)?.Value is string access ? Enum.Parse<GlobalAccess>(access) : null;
    }

    /// <summary>
    /// Whether every business reads the rows. What nobody may know, such as who wrote one, stays out of them.
    /// </summary>
    internal static bool IsReadByEveryone(this IReadOnlyEntityType entity) =>
        entity.GetGlobalAccess() is GlobalAccess.ReadOnly or GlobalAccess.ReadWrite;
}
