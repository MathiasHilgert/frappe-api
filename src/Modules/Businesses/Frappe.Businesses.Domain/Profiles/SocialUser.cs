namespace Frappe.Businesses.Domain.Profiles;

/// <summary>
/// What people write when a network asks who they are. A name of dots alone is nobody's, and its link would go to the front
/// page of the network.
/// </summary>
internal static class SocialUser
{
    /// <summary>The name alone: many write it with the <c>@</c> before it.</summary>
    public static string Read(string? value)
    {
        var user = value?.Trim() ?? string.Empty;
        return user.StartsWith('@', StringComparison.Ordinal) ? user[1..] : user;
    }
}
