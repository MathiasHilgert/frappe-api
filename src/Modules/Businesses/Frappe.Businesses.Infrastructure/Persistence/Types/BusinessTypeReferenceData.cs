using System.Text.Json;
using Frappe.Businesses.Domain.Types;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Businesses.Infrastructure.Persistence.Types;

/// <summary>
/// Brings the table to what <c>business-types.json</c> says, in its order. Changing the catalogue is changing that file.
/// </summary>
internal sealed class BusinessTypeReferenceData : IReferenceData<BusinessesDbContext>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>What the file says.</summary>
    public static async Task<IReadOnlyList<ListedType>> ReadAsync(CancellationToken cancellationToken)
    {
        await using var file = typeof(BusinessTypeReferenceData).Assembly.GetManifestResourceStream(
            "business-types.json"
        )!;
        return (await JsonSerializer.DeserializeAsync<List<ListedType>>(file, Json, cancellationToken))!;
    }

    public async Task LoadAsync(BusinessesDbContext context, CancellationToken cancellationToken)
    {
        var stored = await context.Types.ToDictionaryAsync(type => type.Id, cancellationToken);
        foreach (var (position, listed) in (await ReadAsync(cancellationToken)).Index())
        {
            var code = BusinessTypeCode.Create(listed.Code).Value;
            var name = LocalizedText.Create(listed.Name).Value;
            var description = LocalizedText.Create(listed.Description).Value;
            if (stored.Remove(code, out var type))
                type.Describe(name, description, position);
            else
                context.Types.Add(BusinessType.List(code, name, description, position));
        }

        foreach (var gone in stored.Values)
            gone.Retire();
    }
}
