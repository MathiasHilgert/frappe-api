using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal;
using Frappe.Platform.Persistence.Internal.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Frappe.Platform.Persistence;

/// <summary>
/// Changes many rows where they are, without loading them, and still leaves them in the audit. It is the only way to do it
/// in a module: what EF Core offers for it skips the save, and with it the audit.
/// </summary>
/// <remarks>
/// Only of aggregates: a part changes with the aggregate it is of, which is loaded, or the audit could not say whose it is.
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
    /// <param name="which">Which ones, in words: the audit says it when they are too many to name.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    public static async Task<int> DeleteAuditedAsync<TEntity, TKey>(
        this ModuleDbContext context,
        IQueryable<TEntity> rows,
        Expression<Func<TEntity, TKey>> key,
        string which,
        CancellationToken cancellationToken
    )
        where TEntity : class, IAggregateRoot
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(which);
        var entity = EntityOf<TEntity>(context);
#pragma warning disable RS0030 // This is the way that leaves the rows in the audit.
        if (!AuditReader.IsRecorded(entity))
            return await rows.ExecuteDeleteAsync(cancellationToken);

        var held = await HoldAsync(context, rows, key, key, cancellationToken);
        if (held.Count == 0)
            return 0;

        var ids = held.ConvertAll(row => row.Key);
        var deleted = await context.Set<TEntity>().Where(OneOf(key, ids)).ExecuteDeleteAsync(cancellationToken);
#pragma warning restore RS0030
        IEnumerable<(string Id, string? Fields)> touched =
            held.Count > MostNamed
                ? [("*", AuditReader.CountOf(entity, held.Count, which, set: null))]
                : held.Select(row => (IdOf(entity, row.Key), (string?)null));
        Record(context, entity, AuditTarget.Deleted, touched);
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
    /// <param name="which">Which ones, in words: the audit says it when they are too many to name.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <remarks>It is a change like any other: the version of each row moves, and the row says when and who.</remarks>
    public static async Task<int> UpdateAuditedAsync<TEntity, TKey, TValue>(
        this ModuleDbContext context,
        IQueryable<TEntity> rows,
        Expression<Func<TEntity, TKey>> key,
        Expression<Func<TEntity, TValue>> property,
        TValue value,
        string which,
        CancellationToken cancellationToken
    )
        where TEntity : class, IAggregateRoot
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(property);
        ArgumentException.ThrowIfNullOrWhiteSpace(which);
        var entity = EntityOf<TEntity>(context);
        var set = SettersOf(context, entity, property, value);
#pragma warning disable RS0030 // This is the way that leaves the rows in the audit.
        if (!AuditReader.IsRecorded(entity))
            return await rows.ExecuteUpdateAsync(set, cancellationToken);

        var held = await HoldAsync(context, rows, key, property, cancellationToken);
        if (held.Count == 0)
            return 0;

        var ids = held.ConvertAll(row => row.Key);
        var changed = await context.Set<TEntity>().Where(OneOf(key, ids)).ExecuteUpdateAsync(set, cancellationToken);
#pragma warning restore RS0030
        var name = NameOf(property);
        // One that had the value already did not change, and what is left out is not told: neither is named nor counted.
        var told = held.FindAll(row => AuditReader.IsTold(entity, name, row.Before, value));
        IEnumerable<(string Id, string? Fields)> touched =
            told.Count > MostNamed
                ? [("*", AuditReader.CountOf(entity, told.Count, which, (name, value)))]
                : told.Select(row => (IdOf(entity, row.Key), AuditReader.FieldOf(entity, name, row.Before, value)));
        Record(context, entity, AuditTarget.Changed, touched);
        return changed;
    }

    /// <summary>The value, and what every change of an aggregate moves with it.</summary>
    private static Action<UpdateSettersBuilder<TEntity>> SettersOf<TEntity, TValue>(
        ModuleDbContext context,
        IEntityType entity,
        Expression<Func<TEntity, TValue>> property,
        TValue value
    )
        where TEntity : class, IAggregateRoot
    {
        const string version = nameof(IAggregateRoot.Version);
        var now = (context.Services?.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        var actor = ModuleSaveInterceptor.ActorOf(context.Principal, entity);
        return row =>
        {
            row.SetProperty(property, value);
            row.SetProperty(one => EF.Property<long>(one, version), one => EF.Property<long>(one, version) + 1);
            row.SetProperty(one => EF.Property<DateTimeOffset>(one, ShadowProperties.ModifiedAt), now);
            row.SetProperty(one => EF.Property<string>(one, ShadowProperties.ModifiedBy), actor);
        };
    }

    /// <summary>
    /// The rows that are still what was asked for once nobody else can change them: their ids, and what they had.
    /// </summary>
    private static async Task<List<Held<TKey, TValue>>> HoldAsync<TEntity, TKey, TValue>(
        ModuleDbContext context,
        IQueryable<TEntity> rows,
        Expression<Func<TEntity, TKey>> key,
        Expression<Func<TEntity, TValue>> property,
        CancellationToken cancellationToken
    )
        where TEntity : class
    {
        var found = await rows.AsNoTracking().Select(key).ToListAsync(cancellationToken);
        if (found.Count == 0)
            return [];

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
        return await rows.AsNoTracking()
            .Where(OneOf(key, found))
            .Select(Both(key, property))
            .ToListAsync(cancellationToken);
    }

    /// <summary>Leaves the rows in the entry of this unit of work.</summary>
    private static void Record(
        ModuleDbContext context,
        IEntityType entity,
        string change,
        IEnumerable<(string Id, string? Fields)> rows
    )
    {
        var type = AuditReader.TypeOf(context.Schema, entity);
        context
            .Services!.GetRequiredService<AuditTrail>()
            .Add(rows.Select(row => new AuditTarget(type, row.Id, Name: null, change, row.Fields)));
    }

    private static string IdOf<TKey>(IEntityType entity, TKey key) =>
        Convert.ToString(AuditReader.Stored(KeyOf(entity), key), CultureInfo.InvariantCulture)!;

    /// <summary><c>row => new Held(row.Id, row.Status)</c>.</summary>
    private static Expression<Func<TEntity, Held<TKey, TValue>>> Both<TEntity, TKey, TValue>(
        Expression<Func<TEntity, TKey>> key,
        Expression<Func<TEntity, TValue>> property
    )
    {
        var before = new Renamed(property.Parameters[0], key.Parameters[0]).Visit(property.Body);
        return Expression.Lambda<Func<TEntity, Held<TKey, TValue>>>(
            Expression.New(typeof(Held<TKey, TValue>).GetConstructors()[0], key.Body, before),
            key.Parameters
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

    /// <summary>A row nobody else can change until this unit of work ends.</summary>
    private sealed record Held<TKey, TValue>(TKey Key, TValue Before);

    private sealed class Renamed(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == from ? to : base.VisitParameter(node);
    }
}
