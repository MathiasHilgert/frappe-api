namespace Frappe.Identity.Domain.Subjects;

/// <summary>
/// What to do with a family name, which somebody may not have: leave it, write another or take it away.
/// </summary>
internal readonly record struct FamilyNameChange
{
    private readonly PersonName? _name;
    private readonly bool _isChanged;

    private FamilyNameChange(PersonName? name)
    {
        _name = name;
        _isChanged = true;
    }

    /// <summary>Leaves it as it is.</summary>
    public static FamilyNameChange None => default;

    /// <summary>Takes it away.</summary>
    public static FamilyNameChange Remove => new(null);

    public static FamilyNameChange To(PersonName name) => new(name);

    public PersonName? Apply(PersonName? current) => _isChanged ? _name : current;
}
