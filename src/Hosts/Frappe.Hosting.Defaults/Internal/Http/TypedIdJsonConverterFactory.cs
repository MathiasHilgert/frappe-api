using System.Text.Json;
using System.Text.Json.Serialization;
using Frappe.Platform.Domain;

namespace Frappe.Hosting.Defaults.Internal.Http;

/// <summary>
/// A typed id is its value on the wire: <c>"0193..."</c>, never <c>{ "value": "0193..." }</c>. The public API
/// does not change when the domain wraps an id differently.
/// </summary>
internal sealed class TypedIdJsonConverterFactory : JsonConverterFactory
{
    public static bool IsTypedId(Type typeToConvert) =>
        typeToConvert.IsValueType
        && typeof(IValueObject<Guid>).IsAssignableFrom(typeToConvert)
        && typeToConvert.GetConstructor([typeof(Guid)]) is not null;

    public override bool CanConvert(Type typeToConvert) => IsTypedId(typeToConvert);

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(Converter<>).MakeGenericType(typeToConvert))!;

    private sealed class Converter<TId> : JsonConverter<TId>
        where TId : struct, IValueObject<Guid>
    {
        public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            (TId)Activator.CreateInstance(typeof(TId), reader.GetGuid())!;

        public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.Value);
    }
}
