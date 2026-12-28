using Frappe.Media.Domain;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.GiveUpPicture;

[System]
internal sealed record GiveUpPicture(PictureId PictureId, Revision Revision) : ICommand<Result>;
