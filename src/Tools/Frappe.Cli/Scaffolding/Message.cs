namespace Frappe.Cli.Scaffolding;

/// <summary>A command or a query of a module, read from its code.</summary>
/// <param name="Aggregate">The aggregate whose folder it lives in.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsQuery">Whether it reads.</param>
/// <param name="Result">What it answers, for example <c>Result&lt;OrderId&gt;</c>.</param>
/// <param name="Permission">The permission it asks for; <see langword="null"/> when only the platform runs it.</param>
/// <param name="Fields">Its parameters.</param>
internal sealed record Message(
    Aggregate Aggregate,
    string Name,
    bool IsQuery,
    string Result,
    string? Permission,
    IReadOnlyList<Field> Fields
)
{
    public ModuleFolder Module => Aggregate.Module;

    /// <summary>What happens to the aggregate, as its route calls it: <c>Archival</c>. Only a change has one.</summary>
    public string? Noun { get; init; }

    /// <summary>What it answers when it succeeds; <see langword="null"/> when that is nothing.</summary>
    public string? Value { get; } = Result is "Result" ? null : Result["Result<".Length..^1];

    /// <summary>Whether it brings an aggregate into being.</summary>
    public bool Creates => !IsQuery && string.Equals(Value, Aggregate.Id, StringComparison.Ordinal);

    /// <summary>Whether it is about one aggregate that exists.</summary>
    public bool IsAboutOne => Fields.Any(IsTarget);

    /// <summary>Whether something happens to an aggregate that exists.</summary>
    public bool Changes => !IsQuery && IsAboutOne;

    /// <summary>What the caller sends in the body.</summary>
    public IReadOnlyList<Field> Body { get; } =
    [.. Fields.Where(field => !string.Equals(field.Type, Aggregate.Id, StringComparison.Ordinal))];

    public static Message Find(Workspace files, ModuleFolder module, string name)
    {
        var path = files.Find(module.Application, name + ".cs") switch
        {
            [var only] => only,
            [] => throw new InvalidOperationException(
                $"There is no use case {name} in {module.Name}. Create it with `frappe new command` or `frappe new query`."
            ),
            _ => throw new InvalidOperationException($"{module.Name} has more than one file {name}.cs."),
        };
        var folder = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(path)!)!);
        var aggregate = Directory
            .EnumerateFiles(Path.Combine(module.Domain, folder), "*.cs")
            .Select(file => new Aggregate(module, Path.GetFileNameWithoutExtension(file)))
            .FirstOrDefault(one => string.Equals(one.Plural, folder, StringComparison.Ordinal))
            ?? throw new InvalidOperationException(
                $"No aggregate of {module.Name} gives the folder {folder} its name."
            );
        return Read(files, aggregate, path, name);
    }

    public static Message Read(Workspace files, Aggregate aggregate, string path, string name)
    {
        var code = files.Read(path);
        var type = CodeFile.Type(code, name)
            ?? throw new InvalidOperationException($"The record {name} was not found.");
        var contract = type.BaseList?.Types.FirstOrDefault()?.Type.ToString() ?? string.Empty;
        var isQuery = contract.StartsWith("IQuery<", StringComparison.Ordinal);
        if (!isQuery && !contract.StartsWith("ICommand<", StringComparison.Ordinal))
            throw new InvalidOperationException($"{name} is neither a command nor a query.");

        var permission = type
            .AttributeLists.SelectMany(list => list.Attributes)
            .FirstOrDefault(attribute => attribute.Name.ToString() is "Permission")
            ?.ArgumentList?.Arguments[0]
            .ToString()
            .Trim('"');
        return new(
            aggregate,
            name,
            isQuery,
            contract[(contract.IndexOf('<', StringComparison.Ordinal) + 1)..^1],
            permission,
            Field.Of(files, aggregate.Module, code, name)
        );
    }

    public string Namespace(string layer) => $"{Aggregate.Namespace(layer)}.{Name}";

    public string Folder(string layer) => Path.Combine(layer, Aggregate.Plural, Name);

    private bool IsTarget(Field field) => string.Equals(field.Type, Aggregate.Id, StringComparison.Ordinal);
}
