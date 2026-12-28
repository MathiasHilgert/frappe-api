using Frappe.Media.Domain;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.RetirePicture;

[System]
internal sealed record RetirePicture(PictureId PictureId, PictureUse Use, Revision Revision) : ICommand<Result>;
