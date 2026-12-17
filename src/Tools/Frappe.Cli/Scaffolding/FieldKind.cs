namespace Frappe.Cli.Scaffolding;

/// <summary>What a field of a message is, which decides how the outside world writes it.</summary>
internal enum FieldKind
{
    /// <summary>A type everybody understands, passed on as it is.</summary>
    Plain = 0,

    /// <summary>A typed id, a <see cref="Guid"/> outside the module.</summary>
    Id = 1,

    /// <summary>A value object, a primitive outside the module that has to be validated on its way in.</summary>
    Value = 2,
}
