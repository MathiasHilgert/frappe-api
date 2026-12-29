using System.Text.Json;
using Frappe.Branches.Domain.Branches;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Frappe.Branches.Infrastructure.Persistence;

/// <summary>Ways of serving in one column, written as every enum of the database: <c>{eat_in,pickup}</c>.</summary>
internal static class ServiceColumn
{
    private static readonly Dictionary<Service, string> Written = Enum.GetValues<Service>()
        .ToDictionary(service => service, service => JsonNamingPolicy.SnakeCaseLower.ConvertName(service.ToString()));

    private static readonly Dictionary<string, Service> Read = Written.ToDictionary(
        one => one.Value,
        one => one.Key,
        StringComparer.Ordinal
    );

    public static void HoldsServices(this PrimitiveCollectionBuilder collection) =>
        collection.ElementType(item =>
        {
            item.HasConversion(
                new ValueConverter<Service, string>(service => Written[service], written => Read[written])
            );
            item.HasMaxLength(10);
        });
}
