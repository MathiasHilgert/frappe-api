namespace Frappe.Businesses.Domain.Profiles;

/// <summary>Why the logo that was chosen will not be seen.</summary>
internal enum LogoRefusal
{
    /// <summary>It could not be prepared in time. The same file may do later.</summary>
    Failed,

    /// <summary>There is no such picture, or its file was never uploaded.</summary>
    Missing,

    /// <summary>The file is something else.</summary>
    NotAPicture,

    /// <summary>The file is broken.</summary>
    Unreadable,

    /// <summary>It has more bytes or more points than what is taken.</summary>
    TooBig,
}
