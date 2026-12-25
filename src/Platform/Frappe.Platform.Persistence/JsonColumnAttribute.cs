namespace Frappe.Platform.Persistence;

/// <summary>
/// Marks a value converter to text of a module: the type it converts is kept whole, as JSON, in one column. It is said
/// here and not in the configuration of an entity because EF Core looks inside a type before it reads any, and takes what
/// it finds for tables.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class JsonColumnAttribute : Attribute;
