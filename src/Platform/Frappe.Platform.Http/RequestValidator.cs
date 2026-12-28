using System.Globalization;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Http;

/// <summary>
/// Accumulates the errors of a request while its <c>ToCommand()</c> builds every value object, so a single
/// response lists every invalid field with its path (for example <c>lines[2].quantity</c>).
/// </summary>
public sealed class RequestValidator
{
    /// <summary>
    /// How many it tells at once. A person corrects a few, and a body that is all mistakes would be answered with one many
    /// times its size.
    /// </summary>
    public const int MaxErrors = 100;

    private readonly List<FieldError> _errors;
    private readonly string _prefix;

    public RequestValidator()
        : this([], string.Empty) { }

    private RequestValidator(List<FieldError> errors, string prefix)
    {
        _errors = errors;
        _prefix = prefix;
    }

    /// <summary>
    /// Records the error of a failed value object under the field's path and returns the value of a valid one.
    /// The value of a failed field is never used: <see cref="Build{T}"/> does not run its factory.
    /// </summary>
    public T Field<T>(string name, Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
            return result.Value;

        var path = _prefix + name;
        var error = result.Error;
        if (error.FieldErrors.Count == 0)
            Record([new(path, error.Code, error.Message)]);
        else
            Record(error.FieldErrors.Select(nested => nested with { Field = $"{path}.{nested.Field}" }));

        return default!;
    }

    /// <summary>
    /// Takes the id of something. One that did not come is read as zeros, which would be looked for and not found: the
    /// field is what is wrong.
    /// </summary>
    public Guid Id(string name, Guid value)
    {
        if (value == Guid.Empty)
            Required(_prefix + name);

        return value;
    }

    /// <summary>Maps every element of a list field with a validator scoped to <c>name[index]</c>.</summary>
    public IReadOnlyList<TOut> Each<TIn, TOut>(
        string name,
        IReadOnlyList<TIn>? items,
        Func<TIn, RequestValidator, TOut> map
    )
    {
        ArgumentNullException.ThrowIfNull(map);
        if (items is null)
        {
            Required(_prefix + name);
            return [];
        }

        var mapped = new List<TOut>(items.Count);
        for (var index = 0; index < items.Count && _errors.Count < MaxErrors; index++)
        {
            var path = string.Create(CultureInfo.InvariantCulture, $"{_prefix}{name}[{index}]");
            if (items[index] is { } item)
                mapped.Add(map(item, new RequestValidator(_errors, path + ".")));
            else
                Required(path);
        }

        return mapped;
    }

    /// <summary>Reads a list of plain values, such as codes or languages, each under <c>name[index]</c>.</summary>
    /// <param name="name">The field.</param>
    /// <param name="values">What came. A list that is missing is a mistake.</param>
    /// <param name="create">Makes the value object of one.</param>
    public IReadOnlyList<TOut> Values<TIn, TOut>(
        string name,
        IReadOnlyList<TIn>? values,
        Func<TIn, Result<TOut>> create
    )
    {
        ArgumentNullException.ThrowIfNull(create);
        if (values is null)
        {
            Required(_prefix + name);
            return [];
        }

        var read = new List<TOut>(values.Count);
        for (var index = 0; index < values.Count && _errors.Count < MaxErrors; index++)
            read.Add(Field(string.Create(CultureInfo.InvariantCulture, $"{name}[{index}]"), create(values[index])));

        return read;
    }

    /// <summary>
    /// Takes the value of something that validates several query parameters at once, such as a page or a sort
    /// order. Its errors already name their parameters.
    /// </summary>
    public T Query<T>(Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
            return result.Value;

        Record(result.Error.FieldErrors);
        return default!;
    }

    /// <summary>
    /// Reads an optional filter that takes one of a closed set of states, written as the API writes them:
    /// camelCase.
    /// </summary>
    public TEnum? Choice<TEnum>(string name, string? value)
        where TEnum : struct, Enum
    {
        if (value is null)
            return null;

        foreach (var candidate in Enum.GetValues<TEnum>())
        {
            if (string.Equals(Wire(candidate.ToString()), value, StringComparison.Ordinal))
                return candidate;
        }

        var allowed = string.Join(", ", Enum.GetNames<TEnum>().Select(Wire));
        Record([new(_prefix + name, RequestErrors.UnknownValueCode, $"'{value}' is not one of: {allowed}.")]);
        return null;
    }

    /// <summary>Builds the command when every field was valid; otherwise returns all the field errors at once.</summary>
    public Result<T> Build<T>(Func<T> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        return _errors.Count == 0 ? Result.Of(create()) : Error.Validation(_errors);
    }

    /// <summary>A state as the API writes it: its name in camelCase.</summary>
    private static string Wire(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    private void Required(string path) =>
        Record([new(path, RequestErrors.FieldRequiredCode, $"'{path}' is required.")]);

    private void Record(IEnumerable<FieldError> errors) => _errors.AddRange(errors.Take(MaxErrors - _errors.Count));
}
