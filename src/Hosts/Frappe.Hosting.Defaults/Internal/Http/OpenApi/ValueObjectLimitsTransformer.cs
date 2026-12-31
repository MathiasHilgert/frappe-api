using System.Globalization;
using System.Reflection;
using Frappe.Platform.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Frappe.Hosting.Defaults.Internal.Http.OpenApi;

/// <summary>
/// A request property that declares its value object with <c>[MapsTo&lt;T&gt;]</c> shows that value object's
/// limits. They are read from its constants by name, so the document and <c>Create</c> share one source.
/// </summary>
internal sealed class ValueObjectLimitsTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        var valueObject = context
            .JsonPropertyInfo?.AttributeProvider?.GetCustomAttributes(inherit: false)
            .Select(attribute => attribute.GetType())
            .FirstOrDefault(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(MapsToAttribute<>))
            ?.GetGenericArguments()[0];
        if (valueObject is null)
            return Task.CompletedTask;

        if (Constant(valueObject, "Min") is { } min)
            schema.Minimum = Number(min);

        if (Constant(valueObject, "Max") is { } max)
            schema.Maximum = Number(max);

        if (Constant(valueObject, "MinLength") is { } minLength)
            schema.MinLength = Convert.ToInt32(minLength, CultureInfo.InvariantCulture);

        if (Constant(valueObject, "MaxLength") is { } maxLength)
            schema.MaxLength = Convert.ToInt32(maxLength, CultureInfo.InvariantCulture);

        if (Constant(valueObject, "Format") is string format)
            schema.Format = format;

        return Task.CompletedTask;
    }

    private static object? Constant(Type valueObject, string name) =>
        valueObject.GetField(name, BindingFlags.Public | BindingFlags.Static) is { IsLiteral: true } field
            ? field.GetRawConstantValue()
            : null;

    private static string Number(object value) => Convert.ToString(value, CultureInfo.InvariantCulture)!;
}
