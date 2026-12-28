using Frappe.Media.Domain;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.UsePicture;

[System]
internal sealed record UsePicture(PictureId PictureId, PictureUse Use, Revision Revision, bool WantsInline)
    : ICommand<Result>;
