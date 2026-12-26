using System.Collections.Concurrent;
using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// What a save needs to know of a type of entity. It is the same for every row of it, and asking the model for each one
/// costs more than the work, so it is worked out once.
/// </summary>
internal sealed class SavePlan
{
    private static readonly ConcurrentDictionary<IEntityType, SavePlan> Plans = new();

    private SavePlan(IEntityType entity)
    {
        IsOfTenant = entity.GetGlobalAccess() is null;
        Ownership = entity.FindOwnership();
        Personal =
        [
            .. PersonalProperty
                .Of(entity.ClrType)
                .Select(property => new ProtectedProperty(
                    property,
                    entity.FindProperty(ShadowProperties.Protected(property.Name))!,
                    entity.FindProperty(ShadowProperties.Lookup(property.Name))
                )),
        ];
    }

    /// <summary>Whether its rows belong to the tenant of the unit of work.</summary>
    public bool IsOfTenant { get; }

    /// <summary>What ties the entity to the one that owns it; none when nobody does.</summary>
    public IForeignKey? Ownership { get; }

    public IReadOnlyList<ProtectedProperty> Personal { get; }

    public static SavePlan Of(IEntityType entity) => Plans.GetOrAdd(entity, static type => new(type));
}
