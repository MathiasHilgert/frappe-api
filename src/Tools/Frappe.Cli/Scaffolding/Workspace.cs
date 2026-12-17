using System.Diagnostics;

namespace Frappe.Cli.Scaffolding;

/// <summary>
/// The changes of one command, held in memory until all of them are known to be possible: either every file is
/// written or none is. It never overwrites a file it did not read first.
/// </summary>
internal sealed class Workspace(string root)
{
    private readonly SortedDictionary<string, string> _files = new(StringComparer.Ordinal);
    private readonly HashSet<string> _created = new(StringComparer.Ordinal);

    public string Root => root;

    public bool Exists(string path) => _files.ContainsKey(path) || File.Exists(path);

    public string Read(string path)
    {
        if (_files.TryGetValue(path, out var text))
            return text;

        return File.Exists(path)
            ? File.ReadAllText(path)
            : throw new InvalidOperationException($"{Relative(path)} was not found.");
    }

    /// <summary>The files with a name anywhere under a folder, whether written already or about to be.</summary>
    public IReadOnlyList<string> Find(string folder, string name)
    {
        var onDisk = Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, name, SearchOption.AllDirectories).Where(path => !IsBuildOutput(path))
            : [];
        var pending = _files.Keys.Where(path =>
            path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && string.Equals(Path.GetFileName(path), name, StringComparison.Ordinal)
        );
        return [.. onDisk.Union(pending, StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    public void Create(string path, string text)
    {
        if (Exists(path))
            throw new InvalidOperationException($"{Relative(path)} already exists. Nothing was written.");

        _files[path] = text;
        _created.Add(path);
    }

    public void Change(string path, Func<string, string> change) => _files[path] = change(Read(path));

    /// <summary>Writes everything and formats the C# of it.</summary>
    public async Task SaveAsync(TextWriter output, CancellationToken cancellationToken)
    {
        foreach (var (path, text) in _files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, cancellationToken);
            var line = $"{(_created.Contains(path) ? "created" : "changed")}  {Relative(path)}";
            await output.WriteLineAsync(line.AsMemory(), cancellationToken);
        }

        string[] code = [.. _files.Keys.Where(path => path.EndsWith(".cs", StringComparison.Ordinal))];
        if (code.Length > 0)
            await RunAsync(["csharpier", "format", .. code], cancellationToken);
    }

    /// <summary>Runs <c>dotnet</c> in the repository. Its output shows only when it fails.</summary>
    public async Task RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        ProcessStartInfo start = new("dotnet", arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            WorkingDirectory = root,
        };
        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"`dotnet {arguments[0]}` failed:\n{output}");
    }

    private static bool IsBuildOutput(string path) =>
        path.Split(Path.DirectorySeparatorChar).Any(folder => folder is "bin" or "obj");

    private string Relative(string path) => Path.GetRelativePath(root, path);
}
