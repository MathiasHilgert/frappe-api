namespace Frappe.Media.Domain.Pictures;

internal enum PictureState
{
    /// <summary>Somebody may upload it. Nobody uses it yet.</summary>
    Requested,

    /// <summary>A module uses it, and it is being made smaller.</summary>
    Preparing,

    /// <summary>It is seen.</summary>
    Ready,

    /// <summary>It is no picture that can be used.</summary>
    Refused,

    /// <summary>Nobody uses it any more. It is still seen for some days, where its address was kept.</summary>
    Retired,

    /// <summary>Its files are being deleted, so nobody uses it again.</summary>
    Going,
}
