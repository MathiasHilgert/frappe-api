using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Fakes;

/// <summary>Three types, each called by its code in capitals.</summary>
internal sealed class FakeBusinessTypes : IBusinessTypes
{
    private static readonly string[] Codes = ["restaurant", "bar", "cafe"];

    public static IReadOnlyDictionary<string, LocalizedText> Names { get; } =
        Codes.ToDictionary(code => code, NameOf, StringComparer.Ordinal);

    public static LocalizedText NameOf(string code) =>
        LocalizedText
            .Create(new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = code.ToUpperInvariant() })
            .Value;

    public Task<IReadOnlyList<BusinessType>> ListOfferedAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<BusinessType>>([
            .. Codes
                .Index()
                .Select(type =>
                    BusinessType.List(BusinessBuilder.Type(type.Item), NameOf(type.Item), NameOf(type.Item), type.Index)
                ),
        ]);

    public Task<IReadOnlyList<LocalizedText>> NamesOfAsync(
        IReadOnlyList<BusinessTypeCode> codes,
        CancellationToken cancellationToken
    ) => Task.FromResult<IReadOnlyList<LocalizedText>>([.. codes.Select(code => NameOf(code.Value))]);
}
