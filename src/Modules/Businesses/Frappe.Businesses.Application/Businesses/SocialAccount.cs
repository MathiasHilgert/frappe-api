namespace Frappe.Businesses.Application.Businesses;

/// <summary>An account in a social network.</summary>
/// <param name="User">Its name there, as it was written.</param>
/// <param name="Url">Where it is.</param>
internal sealed record SocialAccount(string User, string Url);
