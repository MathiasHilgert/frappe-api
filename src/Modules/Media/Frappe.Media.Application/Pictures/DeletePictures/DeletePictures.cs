using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Media.Application.Pictures.DeletePictures;

/// <summary>Deletes the pictures nobody used, the ones that were refused and the ones taken away long ago.</summary>
[System]
internal sealed record DeletePictures(DateTimeOffset AsOf) : ICommand<Result>;
