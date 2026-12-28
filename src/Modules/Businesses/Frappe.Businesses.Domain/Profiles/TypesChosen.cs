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

    public static Error TooMany { get; } =
        Error.Validation(TooManyCode, $"A business has up to {MaxOthers} types besides the main one.");

    public BusinessTypeCode Main { get; }

    public IReadOnlyList<BusinessTypeCode> Others { get; }

    public static Result<TypesChosen> Create(BusinessTypeCode main, IReadOnlyList<BusinessTypeCode> others)
    {
        if (others.Count > MaxOthers)
            return TooMany;

        return others.Prepend(main).Distinct().Count() == others.Count + 1
            ? new TypesChosen(main, [.. others])
            : Error.Validation(RepeatedCode, "A business has each type only once.");
    }
}
