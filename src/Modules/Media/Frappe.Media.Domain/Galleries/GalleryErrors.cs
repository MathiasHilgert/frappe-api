using Frappe.Platform.Primitives;

namespace Frappe.Media.Domain.Galleries;

internal static class GalleryErrors
{
    public const string NoVersionCode = "media.gallery.no_version";
    public const string NotErasedCode = "media.gallery.not_erased";

    /// <summary>Nobody knows whether it is news.</summary>
    public static readonly Error NoVersion = Error.BusinessRule(
        NoVersionCode,
        "The event does not say of which version of the business it is."
    );

    public static readonly Error NotErased = Error.BusinessRule(
        NotErasedCode,
        "The files of a business that was erased could not be deleted. The next run tries again."
    );
}
