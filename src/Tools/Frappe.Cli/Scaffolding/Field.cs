namespace Frappe.Cli.Scaffolding;

/// <summary>One parameter of a command, a query or an event.</summary>
/// <param name="Name">Its name, as the record declares it.</param>
/// <param name="Type">Its type, as the record writes it.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Primitive">The type that carries it outside the module.</param>
/// <param name="Namespace">Where the type lives, when the module declares it.</param>
internal sealed record Field(string Name, string Type, FieldKind Kind, string Primitive, string? Namespace)
{
    /// <summary>Its name in JSON.</summary>
    public string Json => Words.Camel(Name);

    /// <summary>C# for a value a test can send from outside.</summary>
    public string Sample => SampleOf(Primitive);

    /// <summary>C# for a value a test can hold inside the module.</summary>
    public string Typed =>
        Kind switch
        {
            FieldKind.Id => $"{Type}.New()",
            FieldKind.Value => $"{Type}.Create({Sample}).Value",
            _ => Sample,
        };

    /// <summary>The parameters of a record of the module, resolved against its Domain project.</summary>
    public static IReadOnlyList<Field> Of(Workspace files, ModuleFolder module, string code, string record)
    {
        var type = CodeFile.Type(code, record)
            ?? throw new InvalidOperationException($"The record {record} was not found.");
        return
        [
            .. CodeFile.Parameters(type).Select(parameter => Resolve(files, module, parameter.Type, parameter.Name)),
        ];
    }

    private static Field Resolve(Workspace files, ModuleFolder module, string type, string name)
    {
        if (files.Find(module.Domain, type + ".cs") is not [var path, ..])
            return new(name, type, FieldKind.Plain, type, Namespace: null);

        var code = files.Read(path);
        var value = CodeFile
            .Type(code, type)
            ?.BaseList?.Types.Select(one => one.Type.ToString())
            .FirstOrDefault(one => one.StartsWith("IValueObject<", StringComparison.Ordinal));
        if (value is null)
            return new(name, type, FieldKind.Plain, type, CodeFile.NamespaceOf(code));

        var primitive = value["IValueObject<".Length..^1];
        var kind = primitive is "Guid" ? FieldKind.Id : FieldKind.Value;
        return new(name, type, kind, primitive, CodeFile.NamespaceOf(code));
    }

    private static string SampleOf(string type) =>
        type switch
        {
            "Guid" => "Guid.CreateVersion7()",
            "string" => "\"First\"",
            "int" or "long" or "decimal" or "double" => "1",
            "bool" => "true",
            "DateTimeOffset" => "new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero)",
            "DateOnly" => "new DateOnly(2026, 1, 15)",
            "TimeSpan" => "TimeSpan.FromMinutes(1)",
            [.., '?'] => "null",
            _ => "default!",
        };
}
