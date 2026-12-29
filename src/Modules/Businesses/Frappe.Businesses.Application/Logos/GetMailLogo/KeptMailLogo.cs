namespace Frappe.Businesses.Application.Logos.GetMailLogo;

/// <summary>The logo that the mails of a business carry, in PNG; none when it has none.</summary>
internal sealed record KeptMailLogo(byte[]? Png);
