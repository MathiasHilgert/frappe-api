using System.Reflection;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Businesses.Infrastructure.Tenancy;

/// <summary>What an owner is in a business, and in which state it is, as read for one request.</summary>
internal sealed record OwnerMembership(OwnerRole Role, BusinessState State) : Membership
{
    /// <summary>
    /// An owner holds every permission. In a business that is closing or suspended they only look, leave, close it or
    /// open it again, and protect themselves.
    /// </summary>
    /// <param name="message">The command or the query.</param>
    public bool Allows(Type message) =>
        State switch
        {
            BusinessState.Open => true,
            BusinessState.Closing or BusinessState.Suspended => IsQuery(message)
                || IsAlwaysGood(message)
                || message.IsDefined(typeof(EvenWhenStoppedAttribute), inherit: false),
            _ => false,
        };

    private static bool IsAlwaysGood(Type message) =>
        message.GetCustomAttribute<PermissionAttribute>() is { } asked && BusinessPermissions.AreAlwaysGood(asked.Name);

    private static bool IsQuery(Type message) =>
        message
            .GetInterfaces()
            .Any(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IQuery<>));
}
