namespace Frappe.Platform.Domain;

/// <summary>
/// Marks what lets somebody in, or helps to: the hash of a password, a token, a key. The audit says that it changed and
/// never what it is. On a type, it holds wherever the type is used.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Property, Inherited = false)]
public sealed class SecretAttribute : Attribute;
