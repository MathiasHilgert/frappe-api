using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Materials;

/// <summary>The code the industry gives a material, for example <c>steel</c>. The reviewed file says which ones exist.</summary>
internal readonly record struct MaterialCode(string Value) : IValueObject<string>;
