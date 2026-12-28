namespace Frappe.Businesses.Application.Mails;

/// <summary>The one thing a mail asks of whoever reads it.</summary>
/// <param name="Text">What it says.</param>
/// <param name="Page">The page of the console it opens.</param>
internal sealed record BusinessMailButton(string Text, Uri Page);
