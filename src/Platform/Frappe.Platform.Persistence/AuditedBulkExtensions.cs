using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Frappe.Platform.Persistence.Internal.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Frappe.Platform.Persistence;

/// <summary>
/// Changes many rows where they are, without loading them, and still leaves them in the audit. It is the only way to do it
/// in a module: what EF Core offers for it skips the save, and with it the audit.
/// </summary>
/// <remarks>
/// The rows are held first and asked for again, so two of these at once are no conflict: the second one finds what the
/// first left, and the audit names what each of them really changed.
/// </remarks>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Only names of the model are interpolated, quoted. Every value is a parameter."
)]
public static class AuditedBulkExtensions
{
    /// <summary>More things than these are told by how many they were.</summary>
    internal const int MostNamed = 1000;

    private static readonly MethodInfo Contains = typeof(Enumerable)
        .GetMethods()
        .Single(method =>
            string.Equals(method.Name, nameof(Enumerable.Contains), StringComparison.Ordinal)
            && method.GetParameters().Length == 2
        );

    /// <summary>Deletes the rows, and says how many there were.</summary>
    /// <typeparam name="TEntity">The aggregate.</typeparam>
    /// <typeparam name="TKey">Its id.</typeparam>
    /// <param name="context">The context of the module.</param>
    /// <param name="rows">Which ones.</param>
    /// <param name="key">The id of a row.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    public static async Task<int> DeleteAuditedAsync<TEntity, TKey>(
        this ModuleDbContext context,
        IQueryable<TEntity> rows,
        Expression<Func<TEntity, TKey>> key,
        CancellationToken cancellationToken
    )
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(context);
        var held = await HoldAsync(context, rows, key, cancellationToken);
        if (held.Count == 0)
            return 0;

#pragma warning disable RS0030 // This is the way that leaves the rows in the audit.
        var deleted = await context.Set<TEntity>().Where(OneOf(key, held)).ExecuteDeleteAsync(cancellationToken);
#pragma warning restore RS0030
        Record<TEntity, TKey>(context, held, AuditTarget.Deleted, fields: null);
        return deleted;
    }

    /// <summary>Gives one property the same value in every row, and says how many there were.</summary>
    /// <typeparam name="TEntity">The aggregate.</typeparam>
    /// <typeparam name="TKey">Its id.</typeparam>
    /// <typeparam name="TValue">The type of the property.</typeparam>
    /// <param name="context">The context of the module.</param>
    /// <param name="rows">Which ones.</param>
    /// <param name="key">The id of a row.</param>
    /// <param name="property">What changes.</param>
    /// <param name="value">What it is from now on.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    public static async Task<int> UpdateAuditedAsync<TEntity, TKey, TValue>(
        this ModuleDbContext context,
        IQueryable<TEntity> rows,
        Expression<Func<TEntity, TKey>> key,
        Expression<Func<TEntity, TValue>> property,
        TValue value,
        CancellationToken cancellationToken
    )
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(property);
        var held = await HoldAsync(context, rows, key, cancellationToken);
        if (held.Count == 0)
            return 0;

#pragma warning disable RS0030 // This is the way that leaves the rows in the audit.
        var changed = await context
            .Set<TEntity>()
            .Where(OneOf(key, held))
            .ExecuteUpdateAsync(row => row.SetProperty(property, value), cancellationToken);
#pragma warning restore RS0030
        var fields = AuditReader.FieldOf(EntityOf<TEntity>(context), NameOf(property), value);
        // Only what is left out changed.
        if (fields is not null)
            Record<TEntity, TKey>(context, held, AuditTarget.Changed, fields);

        return changed;
    }

    /// <summary>The rows that are still what was asked for once nobody else can change them, by their ids.</summary>
    private static async Task<List<TKey>> HoldAsync<TEntity, TKey>(
        ModuleDbContext context,
        IQueryable<TEntity> rows,
        Expression<Func<TEntity, TKey>> key,
        CancellationToken cancellationToken
    )
        where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(key);
        var found = await rows.AsNoTracking().Select(key).ToListAsync(cancellationToken);
        if (found.Count == 0)
            return found;

        var entity = EntityOf<TEntity>(context);
        var column = KeyOf(entity);
        var name = $"\"{entity.GetSchema()}\".\"{entity.GetTableName()}\"";
        // Always in the same order, so two of them never wait for each other.
        await using var hold = new NpgsqlCommand(
            $"SELECT 1 FROM {name} WHERE \"{column.GetColumnName()}\" = ANY($1) ORDER BY \"{column.GetColumnName()}\" FOR UPDATE",
            (NpgsqlConnection)context.Database.GetDbConnection(),
            (NpgsqlTransaction?)context.Database.CurrentTransaction?.GetDbTransaction()
        );
        hold.Parameters.Add(new NpgsqlParameter { Value = StoredKeys(column, found) });
        await hold.ExecuteNonQueryAsync(cancellationToken);
        return await rows.AsNoTracking().Where(OneOf(key, found)).Select(key).ToListAsync(cancellationToken);
    }

    /// <summary>Leaves the rows in the entry of this unit of work.</summary>
    private static void Record<TEntity, TKey>(ModuleDbContext context, List<TKey> held, string change, string? fields)
        where TEntity : class
    {
        var entity = EntityOf<TEntity>(context);
        if (!AuditReader.IsRecorded(entity))
            return;

        var type = AuditReader.TypeOf(context.Schema, entity);
        var trail = context.Services!.GetRequiredService<AuditTrail>();
        if (held.Count > MostNamed)
        {
            trail.Add([new(type, "*", Name: null, change, AuditReader.CountOf(held.Count))]);
            return;
        }

        var ids = StoredKeys(KeyOf(entity), held);
        trail.Add(
            ids.Cast<object>()
                .Select(id => new AuditTarget(
                    type,
                    Convert.ToString(id, CultureInfo.InvariantCulture)!,
                    Name: null,
                    change,
                    fields
                ))
        );
    }

    private static IEntityType EntityOf<TEntity>(ModuleDbContext context) =>
        context.Model.FindEntityType(typeof(TEntity))
        ?? throw new InvalidOperationException($"{typeof(TEntity).Name} is not of the module '{context.Schema}'.");

    private static IProperty KeyOf(IEntityType entity)
    {
        if (entity.FindPrimaryKey() is { Properties: [var key] })
            return key;

        throw new InvalidOperationException($"{entity.ClrType.Name} has no key of one column.");
    }

    /// <summary>The ids as the column stores them, in an array PostgreSQL takes as one value.</summary>
    private static Array StoredKeys<TKey>(IProperty column, List<TKey> keys)
    {
        var stored = keys.ConvertAll(key => AuditReader.Stored(column, key)!);
        var array = Array.CreateInstance(stored[0].GetType(), stored.Count);
        ((ICollection)stored).CopyTo(array, 0);
        return array;
    }

    /// <summary><c>row => ids.Contains(row.Id)</c>, with the ids as a parameter and not inside the statement.</summary>
    private static Expression<Func<TEntity, bool>> OneOf<TEntity, TKey>(
        Expression<Func<TEntity, TKey>> key,
        List<TKey> ids
    )
    {
        Expression<Func<IEnumerable<TKey>>> parameter = () => ids;
        return Expression.Lambda<Func<TEntity, bool>>(
            Expression.Call(Contains.MakeGenericMethod(typeof(TKey)), parameter.Body, key.Body),
            key.Parameters
        );
    }

    private static string NameOf<TEntity, TValue>(Expression<Func<TEntity, TValue>> property)
    {
        if (property.Body is MemberExpression { Expression: ParameterExpression } member)
            return member.Member.Name;

        throw new ArgumentException("The expression must select a property of the entity itself.", nameof(property));
    }
}
