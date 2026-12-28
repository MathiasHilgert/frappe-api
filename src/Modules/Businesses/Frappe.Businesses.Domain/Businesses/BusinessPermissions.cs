namespace Frappe.Businesses.Domain.Businesses;

/// <summary>The permissions that more than one place of the module names.</summary>
internal static class BusinessPermissions
{
    public const string View = "businesses.business.view";
    public const string Edit = "businesses.business.edit";
    public const string Close = "businesses.business.close";
    public const string Reopen = "businesses.business.reopen";
    public const string ViewOwners = "businesses.owner.view";
    public const string InviteOwners = "businesses.owner.invite";
    public const string RemoveOwners = "businesses.owner.remove";
    public const string Leave = "businesses.owner.leave";
    public const string OfferTransfer = "businesses.ownership_transfer.offer";
    public const string AnswerTransfer = "businesses.ownership_transfer.answer";
    public const string ViewInvitations = "businesses.owner_invitation.view";

    /// <summary>What only the primary owner does. The business asks each time, whatever the session was told.</summary>
    private static readonly HashSet<string> OfPrimaryOwner = new(StringComparer.Ordinal)
    {
        Close,
        Reopen,
        InviteOwners,
        RemoveOwners,
        ViewInvitations,
        OfferTransfer,
    };

    /// <summary>Whether somebody with that place among the owners may use a permission.</summary>
    /// <param name="role">Their place.</param>
    /// <param name="isOffered">Whether the business is offered to them.</param>
    /// <param name="permission">The permission.</param>
    public static bool AreFor(OwnerRole role, bool isOffered, string permission)
    {
        if (permission is AnswerTransfer)
            return isOffered;

        return role is OwnerRole.PrimaryOwner ? permission is not Leave : !OfPrimaryOwner.Contains(permission);
    }

    /// <summary>
    /// Whether it is asked of the business itself, which knows better, also while it is closing or suspended. The rest only
    /// look then.
    /// </summary>
    public static bool AreAlwaysGood(string permission) => permission is Leave or Close or Reopen;

    /// <summary>Whether a business that is like that lets somebody use a permission of theirs.</summary>
    /// <param name="life">What happened to it.</param>
    /// <param name="permission">The permission.</param>
    /// <param name="isToLook">Whether it changes nothing.</param>
    public static bool AreGoodIn(BusinessLife life, string permission, bool isToLook) =>
        permission switch
        {
            Close => !life.IsClosing,
            Reopen => life is { IsClosing: true, SuspendedAt: null },
            Leave => true,
            _ => isToLook || life.State is BusinessState.Open,
        };
}
