namespace Frappe.Results;

/// <summary>
/// A business error: a stable, machine-readable <see cref="Code"/> plus the client-safe <see cref="Parameters"/> that explain it
/// (DOM-04). It carries no human text and no transport details. The hierarchy is <c>closed</c> (C# 15): every kind is declared in this
/// assembly, so a <c>switch</c> over the kinds needs no default arm and a new kind is a compile error (CS8509) wherever it is not handled.
/// </summary>
public closed record Error
{
    protected Error(string code, IReadOnlyCollection<(string Name, object? Value)> parameters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentNullException.ThrowIfNull(parameters);
        var byName = new Dictionary<string, object?>(parameters.Count, StringComparer.Ordinal);
        foreach (var (name, value) in parameters)
        {
            if (!byName.TryAdd(name, value))
            {
                throw new ArgumentException($"Parameter '{name}' is declared twice for error '{code}'.", nameof(parameters));
            }
        }

        Code = code;
        Parameters = byName;
    }

    /// <summary>Stable identifier, lower case, dot separated, prefixed by the module. Part of the public contract.</summary>
    public string Code { get; }

    /// <summary>Facts that explain the error, sent to API clients as they are: strings, numbers, booleans, dates and arrays of those.</summary>
    public IReadOnlyDictionary<string, object?> Parameters { get; }

    /// <summary>
    /// Value equality: same error kind, same code, same parameters (any order; arrays and other sequences compared by content). The
    /// record-generated equality would compare the parameter dictionary by reference.
    /// </summary>
    public virtual bool Equals(Error? other) =>
        other is not null
        && EqualityContract == other.EqualityContract
        && Code == other.Code
        && Parameters.Count == other.Parameters.Count
        && Parameters.All(p => other.Parameters.TryGetValue(p.Key, out var value) && SameValue(p.Value, value));

    public override int GetHashCode()
    {
        var hash = HashCode.Combine(EqualityContract, Code, Parameters.Count);
        foreach (var name in Parameters.Keys.Order(StringComparer.Ordinal))
        {
            hash = HashCode.Combine(hash, name);
        }

        return hash;
    }

    /// <summary>Strings compare as text; other sequences compare element by element, recursively; everything else uses its own equality.</summary>
    private static bool SameValue(object? left, object? right) => (left, right) switch
    {
        (null, null) => true,
        (string, _) or (_, string) => Equals(left, right),
        (System.Collections.IEnumerable a, System.Collections.IEnumerable b) =>
            a.Cast<object?>().SequenceEqual(b.Cast<object?>(), ValueComparer.Instance),
        _ => Equals(left, right),
    };

    /// <summary>Compares parameter values by content.</summary>
    private sealed class ValueComparer : IEqualityComparer<object?>
    {
        public static readonly ValueComparer Instance = new();

        public new bool Equals(object? x, object? y) => SameValue(x, y);

        public int GetHashCode(object? obj) => 0;
    }
}
