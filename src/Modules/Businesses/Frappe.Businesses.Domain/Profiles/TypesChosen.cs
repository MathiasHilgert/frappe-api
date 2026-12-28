using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Domain.Profiles;

/// <summary>What a business is: one type above all, and up to two more, none of them twice.</summary>
internal sealed record TypesChosen
{
    public const int MaxOthers = 2;
    public const string TooManyCode = "businesses.type.too_many";
    public const string RepeatedCode = "businesses.type.repeated";

    private TypesChosen(BusinessTypeCode main, IReadOnlyList<BusinessTypeCode> others)
    {
        Main = main;
        Others = others;
    }

    public BusinessTypeCode Main { get; }

    public IReadOnlyList<BusinessTypeCode> Others { get; }

    /// <summary>All of them, the main one first.</summary>
    public IEnumerable<BusinessTypeCode> All => Others.Prepend(Main);

    public static Result<TypesChosen> Create(BusinessTypeCode main, IReadOnlyList<BusinessTypeCode> others)
    {
        if (others.Count > MaxOthers)
            return Error.Validation(TooManyCode, $"A business has up to {MaxOthers} types besides the main one.");

        return others.Prepend(main).Distinct().Count() == others.Count + 1
            ? new TypesChosen(main, [.. others])
            : Error.Validation(RepeatedCode, "A business has each type only once.");
    }
}
