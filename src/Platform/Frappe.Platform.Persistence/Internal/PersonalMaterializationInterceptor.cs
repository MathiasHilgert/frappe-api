using Frappe.Platform.Persistence.Internal.Personal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>Decrypts the personal value objects of an entity as it is loaded.</summary>
internal sealed class PersonalMaterializationInterceptor : IMaterializationInterceptor
{
    public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
    {
        var personal = PersonalProperty.Of(materializationData.EntityType.ClrType);
        if (personal.Count == 0)
            return entity;

        var context = (ModuleDbContext)materializationData.Context;
        var protector = context.Services!.GetRequiredService<PersonalDataProtector>();
        var tenant = materializationData.EntityType.GetGlobalAccess() is null
            ? materializationData.GetPropertyValue<Guid>(ShadowProperties.TenantId)
            : PersonalDataProtector.NoTenant;
        foreach (var property in personal)
        {
            var stored = materializationData.GetPropertyValue<string?>(ShadowProperties.Protected(property.Name));
            if (stored is null)
                continue;

            var location = PersonalLocations.Of(materializationData.EntityType, property.Name, key =>
                materializationData.GetPropertyValue(key.Name)
            );
            var plaintext = protector.Unprotect(tenant, location, stored);
            property.Write(entity, plaintext);
            // What nobody tracks is never saved.
            if (materializationData.QueryTrackingBehavior is null or QueryTrackingBehavior.TrackAll)
                context.Opened.Remember(entity, property.Name, stored, plaintext);
        }

        return entity;
    }
}
