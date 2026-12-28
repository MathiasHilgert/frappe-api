using Frappe.Media.Application.Ports;
using Frappe.Media.Domain.Pictures;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.RequestPicture;

[Permission("media.picture.upload")]
[Requires<IPictureStore>]
internal sealed record RequestPicture(PictureFormat Format) : ICommand<Result<RequestedPicture>>;
