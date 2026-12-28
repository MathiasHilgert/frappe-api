using Frappe.Platform.Application.Abstractions.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Frappe.Platform.Modules;

public static class AddressProofModuleExtensions
{
    /// <summary>
    /// Says that this module sends links to mail addresses, and that whoever has one may register with that address
    /// without a code. Several modules may say it.
    /// </summary>
    /// <param name="module">The module.</param>
    /// <typeparam name="TProof">Tells which address a token was sent to.</typeparam>
    public static IModuleBuilder ProvesAddresses<TProof>(this IModuleBuilder module)
        where TProof : class, IAddressProof
    {
        ArgumentNullException.ThrowIfNull(module);
        module.Services.TryAddEnumerable(ServiceDescriptor.Scoped<IAddressProof, TProof>());
        return module;
    }
}
