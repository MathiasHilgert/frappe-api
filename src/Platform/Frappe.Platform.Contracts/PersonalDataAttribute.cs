namespace Frappe.Platform.Contracts;

/// <summary>
/// Marks what a facade answers of a person, or of what is often one's: a name, an address of mail, a telephone. Whoever
/// asks uses it and forgets it, so no message is made of it but of its id. A contract is made of plain values, and none
/// of them would say what it is.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class PersonalDataAttribute : Attribute;
