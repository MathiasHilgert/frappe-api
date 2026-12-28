using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Media.Application.Galleries.SettleGallery;

/// <summary>Module-private: what everybody sees of a business may not be what it should.</summary>
[InternalMessage("gallery.changed")]
internal sealed record GalleryChanged : IInternalMessage;
