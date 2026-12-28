using Frappe.Platform.Primitives;

namespace Frappe.Media.Domain.Pictures;

internal static class PictureErrors
{
    public const string TooManyWaitingCode = "media.picture.too_many_waiting";
    public const string TooManyTodayCode = "media.picture.too_many_today";
    public const string NotPreparedCode = "media.picture.not_prepared";

    public const string GalleryChangedCode = "media.picture.gallery_changed";

    public static readonly Error TooManyWaiting = Error.Conflict(
        TooManyWaitingCode,
        "Too many pictures were asked for and never used. They are forgotten after a day: use one of them, or try later."
    );

    /// <summary>Whoever prepares it did not, and may do it later.</summary>
    public static readonly Error NotPrepared = Error.Conflict(
        NotPreparedCode,
        "The picture could not be prepared now. It is tried again."
    );

    /// <summary>The business was closed or opened since the picture was shown, so it may not be there any more.</summary>
    public static readonly Error GalleryChanged = Error.Conflict(
        GalleryChangedCode,
        "The business was closed or opened meanwhile. The picture is shown again."
    );

    public static Error TooManyToday(TimeSpan retryAfter) =>
        Error.TooSoon(TooManyTodayCode, "The business asked for too many pictures today.", retryAfter);
}
