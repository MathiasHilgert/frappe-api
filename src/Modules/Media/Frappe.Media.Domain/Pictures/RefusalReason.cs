namespace Frappe.Media.Domain.Pictures;

/// <summary>Why a picture cannot be used.</summary>
internal enum RefusalReason
{
    /// <summary>Nobody uploaded it, or it is of somebody else.</summary>
    Missing,

    /// <summary>The file is of another kind, whatever its name says.</summary>
    NotAPicture,

    /// <summary>It is a picture, and it is damaged.</summary>
    Unreadable,

    /// <summary>It takes too many bytes, or opens into too many points.</summary>
    TooBig,

    /// <summary>It could not be prepared in time. The same file may do later.</summary>
    Failed,
}
