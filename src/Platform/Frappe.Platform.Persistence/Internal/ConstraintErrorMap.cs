using Frappe.Platform.Primitives;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>Every module's constraint errors, by constraint name.</summary>
internal sealed class ConstraintErrorMap
{
    private readonly Dictionary<string, Error> _errors = new(StringComparer.Ordinal);

    public ConstraintErrorMap(IEnumerable<IConstraintErrors> modules)
    {
        foreach (var (constraint, error) in modules.SelectMany(module => module.Map))
        {
            if (!_errors.TryAdd(constraint, error))
                throw new InvalidOperationException($"The constraint '{constraint}' is mapped to an error twice.");
        }
    }

    public Error? Find(string? constraint) => constraint is null ? null : _errors.GetValueOrDefault(constraint);
}
