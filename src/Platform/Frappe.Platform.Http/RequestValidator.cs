using System.Globalization;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Http;

/// <summary>
/// Accumulates the errors of a request while its <c>ToCommand()</c> builds every value object, so a single
/// response lists every invalid field with its path (for example <c>lines[2].quantity</c>).
/// </summary>
public sealed class RequestValidator
{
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
            _errors.Add(new FieldError(path, error.Code, error.Message));
        else
            _errors.AddRange(error.FieldErrors.Select(nested => nested with { Field = $"{path}.{nested.Field}" }));

        return default!;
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
        for (var index = 0; index < items.Count; index++)
        {
            var path = string.Create(CultureInfo.InvariantCulture, $"{_prefix}{name}[{index}]");
            if (items[index] is { } item)
                mapped.Add(map(item, new RequestValidator(_errors, path + ".")));
            else
                Required(path);
        }

        return mapped;
    }

    /// <summary>Builds the command when every field was valid; otherwise returns all the field errors at once.</summary>
    /// <summary>
    /// Takes the value of something that validates several query parameters at once, such as a page or a sort
    /// order. Its errors already name their parameters.
    /// </summary>
    public T Query<T>(Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
            return result.Value;

        _errors.AddRange(result.Error.FieldErrors);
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
        _errors.Add(
            new FieldError(_prefix + name, RequestErrors.UnknownValueCode, $"'{value}' is not one of: {allowed}.")
        );
        return null;
    }

    public Result<T> Build<T>(Func<T> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        return _errors.Count == 0 ? Result.Of(create()) : Error.Validation(_errors);
    }

    /// <summary>A state as the API writes it: its name in camelCase.</summary>
    private static string Wire(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    private void Required(string path) =>
        _errors.Add(new FieldError(path, RequestErrors.FieldRequiredCode, $"'{path}' is required."));
}
