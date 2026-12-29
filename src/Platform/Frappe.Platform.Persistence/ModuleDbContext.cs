using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Persistence.Internal.Conventions;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Persistence;

/// <summary>
/// The base of every module's DbContext. It owns one schema and applies the platform's conventions to every
/// entity: the tenant column, its filter, its place in every key and unique index, the aggregate version, audit columns, value object
/// converters and the encryption of personal data. An entity declared with
/// <see cref="GlobalTableExtensions.IsGlobal{TEntity}"/> belongs to no tenant and gets none of what depends on it;
/// only a <see cref="GlobalAccess.Private"/> one keeps personal data.
/// </summary>
public abstract class ModuleDbContext : DbContext
{
    private IServiceProvider? _services;

    protected ModuleDbContext(DbContextOptions options, string schema)
        : base(options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        Schema = schema;
    }

    /// <summary>The module's schema: every table of this context lives in it.</summary>
    public string Schema { get; }

    /// <summary>The tenant of the current unit of work. With no tenant, the filter matches nothing.</summary>
    internal Guid CurrentTenantId => Principal?.TenantId?.Value ?? Guid.Empty;

    internal ICurrentPrincipal? Principal => Services?.GetService<ICurrentPrincipal>();

    /// <summary>What the personal values it loaded said.</summary>
    internal OpenedValues Opened { get; } = new();

    /// <summary>Whether its entities were compared with what was loaded, by whoever is saving them.</summary>
    internal bool IsCompared { get; set; }

    /// <summary>The scope the context was resolved from; <see langword="null"/> at design time and in the Migrator, which creates the context itself.</summary>
    internal IServiceProvider? Services =>
        _services ??= this.GetService<IDbContextOptions>()
            .FindExtension<CoreOptionsExtension>()
            ?.ApplicationServiceProvider;

    protected sealed override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);
        ValueObjectConventions.Apply(configurationBuilder, GetType().Assembly);
    }

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);
        ModelConventions.Apply(modelBuilder, this);
        MessagingTables.Map(modelBuilder);
    }
}
