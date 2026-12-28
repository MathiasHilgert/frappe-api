namespace Frappe.Businesses.Domain.Businesses;

/// <summary>The permissions that more than one place of the module names.</summary>
internal static class BusinessPermissions
{
    public const string View = "businesses.business.view";
    public const string Edit = "businesses.business.edit";
    public const string ViewOwners = "businesses.owner.view";
    public const string InviteOwners = "businesses.owner.invite";
    public const string RemoveOwners = "businesses.owner.remove";
    public const string Leave = "businesses.owner.leave";
    public const string ViewInvitations = "businesses.owner_invitation.view";

    /// <summary>What only the primary owner does. The business asks each time, whatever the session was told.</summary>
    private static readonly HashSet<string> OfPrimaryOwner = new(StringComparer.Ordinal)
    {
        InviteOwners,
        RemoveOwners,
        ViewInvitations,
    };

    /// <summary>Whether somebody with that place among the owners may use a permission.</summary>
    public static bool AreFor(OwnerRole role, string permission) =>
        role is OwnerRole.PrimaryOwner ? permission is not Leave : !OfPrimaryOwner.Contains(permission);

    /// <summary>Whether it is good in a business that is closing or suspended, where the rest only look.</summary>
    public static bool AreAlwaysGood(string permission) => permission is Leave;
}
