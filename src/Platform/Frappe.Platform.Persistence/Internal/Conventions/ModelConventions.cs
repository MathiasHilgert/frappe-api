using System.Linq.Expressions;
using System.Reflection;
using Frappe.Platform.Application.Abstractions.Sagas;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal.Conventions;

/// <summary>What <see cref="ModuleDbContext"/> does for every entity without the developer writing it.</summary>
internal static class ModelConventions
{
    public const string LookupAnnotation = "Frappe:PersonalLookup:";
    public const string UniqueLookupAnnotation = "Frappe:PersonalLookupUnique:";

    private static readonly MethodInfo PropertyMethod = typeof(EF)
        .GetMethod(nameof(EF.Property))!
        .MakeGenericMethod(typeof(Guid));

    private static readonly PropertyInfo CurrentTenant = typeof(ModuleDbContext).GetProperty(
        nameof(ModuleDbContext.CurrentTenantId),
        BindingFlags.Instance | BindingFlags.NonPublic
    )!;

    public static void Apply(ModelBuilder modelBuilder, ModuleDbContext context)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes().ToList())
        {
            if (entity.GetGlobalAccess() is null)
                MapTenant(modelBuilder, entity, context);
            else
            {
                EnsureNothingInItBelongsToATenant(entity);
                KeepCascadesOffWhatIsOnlyRead(entity);
                MapPersonalProperties(entity, tenant: null);
            }

            foreach (var property in entity.GetProperties().ToList())
                MapProperty(property);

            if (typeof(IAggregateRoot).IsAssignableFrom(entity.ClrType))
                MapAggregateRoot(entity);

            if (typeof(SagaState).IsAssignableFrom(entity.ClrType))
                MapSagaState(entity);
        }

        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(entity => entity.GetGlobalAccess() is null))
            CarryTheTenantInItsKeys(entity);

        EnsureNoTableIsBothGlobalAndOfATenant(modelBuilder);
        EnsureNoTwoPersonalValuesShareAColumn(modelBuilder);
    }

    /// <summary>
    /// The column of a personal value takes the name of its property. A part of an entity kept in the same table,
    /// with a property of the same name, would be written over it.
    /// </summary>
    private static void EnsureNoTwoPersonalValuesShareAColumn(ModelBuilder modelBuilder)
    {
        var shared = modelBuilder
            .Model.GetEntityTypes()
            .Where(entity => entity.GetTableName() is not null)
            .SelectMany(entity =>
                PersonalProperty
                    .Of(entity.ClrType)
                    .Select(personal => (Table: entity.GetSchemaQualifiedTableName(), Entity: entity, personal.Name))
            )
            .GroupBy(value => (value.Table, value.Name))
            .FirstOrDefault(column => column.Count() > 1);
        if (shared is not null)
        {
            throw new InvalidOperationException(
                $"{string.Join(" and ", shared.Select(value => $"{value.Entity.ClrType.Name}.{value.Name}"))} are personal and share a column of '{shared.Key.Table}': give one another name, or a table of its own."
            );
        }
    }

    /// <summary>
    /// The Migrator protects and exempts by table. Two entities that share one and disagree would leave a tenant's
    /// rows in a table nobody checks.
    /// </summary>
    private static void EnsureNoTableIsBothGlobalAndOfATenant(ModelBuilder modelBuilder)
    {
        var shared = modelBuilder
            .Model.GetEntityTypes()
            .Where(entity => !entity.IsOwned() && entity.GetTableName() is not null)
            .GroupBy(entity => (entity.GetSchema(), entity.GetTableName()))
            .FirstOrDefault(table => table.Select(entity => entity.GetGlobalAccess()).Distinct().Count() > 1);
        if (shared is not null)
        {
            throw new InvalidOperationException(
                $"{string.Join(" and ", shared.Select(entity => entity.ClrType.Name))} share the table '{shared.Key.Item2}' and do not agree on whether it is global."
            );
        }
    }

    private static void MapTenant(ModelBuilder modelBuilder, IMutableEntityType entity, ModuleDbContext context)
    {
        var tenant = entity.AddProperty(ShadowProperties.TenantId, typeof(Guid));
        if (!entity.IsOwned())
            modelBuilder.Entity(entity.ClrType).HasQueryFilter(TenantFilter(entity.ClrType, context));

        PrefixUniqueIndexes(entity, tenant);
        MapPersonalProperties(entity, tenant);

        // A referential action runs without row-level security: a cascade from a global row would delete the rows
        // of every tenant at once.
        foreach (var key in entity.GetForeignKeys().Where(key => key.PrincipalEntityType.GetGlobalAccess() is not null))
            key.DeleteBehavior = DeleteBehavior.Restrict;
    }

    /// <summary>
    /// PostgreSQL looks at a foreign key without row-level security: by its id alone, a row of a tenant could hang from
    /// the row of another. So a key between two tables of a tenant is of the tenant and the id together.
    /// </summary>
    private static void CarryTheTenantInItsKeys(IMutableEntityType entity)
    {
        // What is kept in a column of its owner has no key of its own.
        if (entity.IsMappedToJson() || entity.FindPrimaryKey() is not { } own)
            return;

        // EF Core works out the key of a part again when what it points to changes, unless somebody said it.
        entity.SetPrimaryKey(own.Properties);
        var tenant = entity.FindProperty(ShadowProperties.TenantId)!;
        foreach (var key in entity.GetForeignKeys().ToList())
        {
            var principal = key.PrincipalEntityType;
            if (principal.GetGlobalAccess() is not null || key.Properties.Contains(tenant) || IsTheSameRow(key))
                continue;

            EnsureTheTenantGoesWith(key);
            var before = key.PrincipalKey;
            var ofPrincipal = principal.FindProperty(ShadowProperties.TenantId)!;
            IReadOnlyList<IMutableProperty> pointedTo = [ofPrincipal, .. before.Properties];
            key.SetProperties([tenant, .. key.Properties], principal.FindKey(pointedTo) ?? principal.AddKey(pointedTo));

            // Unique in the whole table, it would tell a tenant that another one has that value.
            if (!before.IsPrimaryKey() && !before.GetReferencingForeignKeys().Any())
                principal.RemoveKey(before);

            // Both are part of a key, which has its value from the moment the row is added.
            GiveFromTheStart(principal, ofPrincipal);
            GiveFromTheStart(entity, tenant);
        }
    }

    /// <summary>
    /// A part takes it from what owns it. If it were given to the part, EF Core would not write it when the part takes
    /// the place of another one with its key.
    /// </summary>
    private static void GiveFromTheStart(IMutableEntityType entity, IMutableProperty tenant)
    {
        if (entity.IsOwned())
            return;

        tenant.ValueGenerated = ValueGenerated.OnAdd;
        tenant.SetValueGeneratorFactory((_, _) => new TenantGenerator());
    }

    /// <summary>
    /// What cannot be written with the tenant in the key is told while the model is built, and not when a row is
    /// deleted.
    /// </summary>
    private static void EnsureTheTenantGoesWith(IMutableForeignKey key)
    {
        var (part, whole) = (key.DeclaringEntityType.ClrType.Name, key.PrincipalEntityType.ClrType.Name);
        if (key.DeleteBehavior == DeleteBehavior.SetNull)
        {
            throw new InvalidOperationException(
                $"{part} points to {whole} with {nameof(DeleteBehavior.SetNull)}, which would empty its tenant too: use {nameof(DeleteBehavior.ClientSetNull)}."
            );
        }

        if (key.PrincipalEntityType.GetForeignKeys().Any(IsTheSameRow))
        {
            throw new InvalidOperationException(
                $"{part} points to {whole}, which is kept in the row of its owner and has no tenant of its own there: give {whole} a table, or make {part} a part of its owner."
            );
        }
    }

    /// <summary>A part kept in the row of what owns it: nothing in the database points from one to the other.</summary>
    private static bool IsTheSameRow(IMutableForeignKey key) =>
        key.DeclaringEntityType.FindPrimaryKey()?.Properties.SequenceEqual(key.Properties) == true
        && string.Equals(
            key.DeclaringEntityType.GetSchemaQualifiedTableName(),
            key.PrincipalEntityType.GetSchemaQualifiedTableName(),
            StringComparison.Ordinal
        );

    /// <summary>
    /// A referential action writes without asking for the right to: deleting a row the application may write would
    /// delete, or empty the key of, rows in a table it may only read.
    /// </summary>
    private static void KeepCascadesOffWhatIsOnlyRead(IMutableEntityType entity)
    {
        if (entity.GetGlobalAccess() != GlobalAccess.ReadOnly)
            return;

        foreach (
            var key in entity
                .GetForeignKeys()
                .Where(key => key.PrincipalEntityType.GetGlobalAccess() == GlobalAccess.ReadWrite)
        )
            key.DeleteBehavior = DeleteBehavior.Restrict;
    }

    /// <summary>
    /// A key to a tenant's row would show that it exists, and a saga follows the messages of one tenant. What
    /// everyone reads holds no personal data either, nor a key to a row that is private. Only relationships are
    /// seen: an id kept as a plain value is not.
    /// </summary>
    private static void EnsureNothingInItBelongsToATenant(IMutableEntityType entity)
    {
        var name = entity.ClrType.Name;
        if (entity.BaseType is { } parent)
        {
            throw new InvalidOperationException(
                $"{name} is global and inherits from {parent.ClrType.Name}: a global entity shares its table with no other."
            );
        }

        if (entity.FindProperty(ShadowProperties.TenantId) is not null)
            throw new InvalidOperationException($"{name} is global and has a {ShadowProperties.TenantId}.");

        if (!entity.IsOwned() && entity.GetTableName() is null)
            throw new InvalidOperationException($"{name} is global and maps to no table: only a table can be global.");

        if (entity.GetForeignKeys().FirstOrDefault(key => key.PrincipalEntityType.GetGlobalAccess() is null) is { } key)
        {
            throw new InvalidOperationException(
                $"{name} is global and points to {key.PrincipalEntityType.ClrType.Name}, which belongs to a tenant."
            );
        }

        if (entity.IsReadByEveryone())
            EnsureNothingInItIsPrivate(entity);

        if (typeof(SagaState).IsAssignableFrom(entity.ClrType))
            throw new InvalidOperationException($"{name} is global and is a saga, which belongs to a tenant.");
    }

    private static void EnsureNothingInItIsPrivate(IMutableEntityType entity)
    {
        var name = entity.ClrType.Name;
        if (PersonalProperty.Of(entity.ClrType).Count > 0)
        {
            throw new InvalidOperationException(
                $"{name} is read by every business and holds personal data, which belongs to a tenant or to a table that is {nameof(GlobalAccess.Private)}."
            );
        }

        var shown = entity
            .GetForeignKeys()
            .FirstOrDefault(key => key.PrincipalEntityType.GetGlobalAccess() == GlobalAccess.Private);
        if (shown is not null)
        {
            throw new InvalidOperationException(
                $"{name} is read by every business and points to {shown.PrincipalEntityType.ClrType.Name}, which is private."
            );
        }
    }

    /// <summary><c>entity => EF.Property&lt;Guid&gt;(entity, "TenantId") == context.CurrentTenantId</c>, read per query.</summary>
    private static LambdaExpression TenantFilter(Type entity, ModuleDbContext context)
    {
        var parameter = Expression.Parameter(entity, "entity");
        var column = Expression.Call(PropertyMethod, parameter, Expression.Constant(ShadowProperties.TenantId));
        var current = Expression.Property(Expression.Constant(context), CurrentTenant);
        return Expression.Lambda(Expression.Equal(column, current), parameter);
    }

    /// <summary>
    /// Prepends the tenant to every unique index, so one tenant's row never blocks another's and a constraint
    /// error never reveals that the other row exists.
    /// </summary>
    private static void PrefixUniqueIndexes(IMutableEntityType entity, IMutableProperty tenant)
    {
        foreach (var index in entity.GetIndexes().Where(index => index.IsUnique).ToList())
        {
            if (index.Properties[0] == tenant)
                continue;

            IReadOnlyList<IMutableProperty> properties = [tenant, .. index.Properties.Cast<IMutableProperty>()];
            var databaseName = index.FindAnnotation(RelationalAnnotationNames.Name)?.Value as string;
            var filter = index.GetFilter();
            var name = index.Name;
            entity.RemoveIndex(index);

            var prefixed = name is null ? entity.AddIndex(properties) : entity.AddIndex(properties, name);
            prefixed.IsUnique = true;
            if (databaseName is not null)
                prefixed.SetDatabaseName(databaseName);

            if (filter is not null)
                prefixed.SetFilter(filter);
        }
    }

    private static void MapPersonalProperties(IMutableEntityType entity, IMutableProperty? tenant)
    {
        EnsureLookupsAreOfPersonalValues(entity);
        foreach (var personal in PersonalProperty.Of(entity.ClrType))
        {
            var column = Naming.SnakeCase(personal.Name);
            var ciphertext = entity.AddProperty(ShadowProperties.Protected(personal.Name), typeof(string));
            ciphertext.IsNullable = true;
            ciphertext.SetColumnName(column);

            if (entity.FindAnnotation(LookupAnnotation + personal.Name) is null)
                continue;

            var lookup = entity.AddProperty(ShadowProperties.Lookup(personal.Name), typeof(byte[]));
            lookup.IsNullable = true;
            lookup.SetColumnName(column + "_lookup");
            var index = tenant is null ? entity.AddIndex([lookup]) : entity.AddIndex([tenant, lookup]);
            index.IsUnique = entity.FindAnnotation(UniqueLookupAnnotation + personal.Name) is not null;
        }
    }

    /// <summary>A lookup of anything else would be ignored, and what it was meant to keep unique would not be.</summary>
    private static void EnsureLookupsAreOfPersonalValues(IMutableEntityType entity)
    {
        var personal = PersonalProperty.Of(entity.ClrType).Select(property => LookupAnnotation + property.Name);
        var stray = entity
            .GetAnnotations()
            .Select(annotation => annotation.Name)
            .Where(name => name.StartsWith(LookupAnnotation, StringComparison.Ordinal))
            .Except(personal, StringComparer.Ordinal)
            .FirstOrDefault();
        if (stray is not null)
        {
            throw new InvalidOperationException(
                $"{entity.ClrType.Name}.{stray[LookupAnnotation.Length..]} has a personal lookup and is not a value object marked [Personal]."
            );
        }
    }

    private static void MapProperty(IMutableProperty property)
    {
        // Ids are minted by the domain, never by the database.
        if (property.IsPrimaryKey())
            property.ValueGenerated = ValueGenerated.Never;

        var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
        if (type.IsEnum && property.GetValueConverter() is null)
            property.SetValueConverter(typeof(SnakeCaseEnumConverter<>).MakeGenericType(type));
    }

    private static void MapAggregateRoot(IMutableEntityType entity)
    {
        entity.AddIgnored(nameof(IAggregateRoot.DomainEvents));
        entity.FindProperty(nameof(IAggregateRoot.Version))!.IsConcurrencyToken = true;

        entity.AddProperty(ShadowProperties.CreatedAt, typeof(DateTimeOffset));
        entity.AddProperty(ShadowProperties.CreatedBy, typeof(string)).IsNullable = false;
        entity.AddProperty(ShadowProperties.ModifiedAt, typeof(DateTimeOffset));
        entity.AddProperty(ShadowProperties.ModifiedBy, typeof(string)).IsNullable = false;
    }

    /// <summary>
    /// Two starts of one saga can arrive at once. Only a unique index on the correlation key stops both from
    /// creating it, so a saga without one does not build a model.
    /// </summary>
    private static void MapSagaState(IMutableEntityType entity)
    {
        entity.AddIgnored(nameof(SagaState.IsCompleted));
        entity.FindProperty(nameof(SagaState.Version))!.IsConcurrencyToken = true;
        if (!entity.GetIndexes().Any(index => index.IsUnique))
        {
            throw new InvalidOperationException(
                $"{entity.ClrType.Name} has no unique index. Declare one on the property its saga correlates on."
            );
        }
    }
}
