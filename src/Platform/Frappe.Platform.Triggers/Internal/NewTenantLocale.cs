using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Domain;

namespace Frappe.Platform.Triggers.Internal;

internal sealed class NewTenantLocale(ExecutionState state, LocaleResolver resolver) : INewTenantLocale
{
    public void Settle(Locale tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        state.SpeakUnlessAsked(resolver.DefaultsFor(tenant));
    }
}
