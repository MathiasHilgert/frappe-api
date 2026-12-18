using System.Text.Json;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence;
using Frappe.Widgets.Domain.Materials;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Materials;

/// <summary>Brings the table to what <c>materials.json</c> says. Changing the catalogue is changing that file.</summary>
internal sealed class MaterialReferenceData : IReferenceData<WidgetsDbContext>
{
    public async Task LoadAsync(WidgetsDbContext context, CancellationToken cancellationToken)
    {
        await using var file = typeof(MaterialReferenceData).Assembly.GetManifestResourceStream("materials.json")!;
        var listed = await JsonSerializer.DeserializeAsync<Dictionary<string, Dictionary<string, string>>>(
            file,
            cancellationToken: cancellationToken
        );
        var stored = await context.Materials.ToDictionaryAsync(material => material.Id, cancellationToken);

        foreach (var (code, translations) in listed!)
        {
            var name = LocalizedText.Create(translations).Value;
            if (stored.Remove(new(code), out var material))
                material.Describe(name);
            else
                context.Materials.Add(Material.List(new(code), name));
        }

        foreach (var gone in stored.Values)
            gone.Retire();
    }
}
