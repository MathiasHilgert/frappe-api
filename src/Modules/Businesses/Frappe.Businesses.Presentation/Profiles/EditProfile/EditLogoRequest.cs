using System.Text.Json.Serialization;

namespace Frappe.Businesses.Presentation.Profiles.EditProfile;

/// <summary>The logo there will be.</summary>
/// <param name="PictureId">The picture, as <c>POST /pictures</c> named it when its file was uploaded.</param>
internal sealed record EditLogoRequest([property: JsonRequired] Guid PictureId);
