namespace Frappe.Media.Application.Pictures.RequestPicture;

/// <summary>A picture that is about to be uploaded. Send its file, and then its id to whatever is going to use it.</summary>
/// <param name="Id">Its id.</param>
/// <param name="UploadUrl">Where to PUT the file.</param>
/// <param name="UploadHeaders">The headers to send with it, with those values.</param>
/// <param name="ExpiresAt">Until when it may be uploaded.</param>
internal sealed record RequestedPicture(
    Guid Id,
    Uri UploadUrl,
    IReadOnlyDictionary<string, string> UploadHeaders,
    DateTimeOffset ExpiresAt
)
{
    // Whoever has the address uploads with it: it never appears in a log or a debugger string.
    public override string ToString() => nameof(RequestedPicture);
}
