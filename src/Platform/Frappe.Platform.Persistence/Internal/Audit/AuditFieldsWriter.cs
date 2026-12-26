using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Frappe.Platform.Domain;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// Writes the fields that changed as a JSON array. One writes those of every aggregate of a save, one after another, in the
/// same memory.
/// </summary>
internal sealed class AuditFieldsWriter : IDisposable
{
    private const string LongValue = "long";

    /// <summary>Nothing of it reaches a page as it is, so a letter is written as a letter. A number may be none.</summary>
    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private readonly ArrayBufferWriter<byte> _array = new();
    private readonly ArrayBufferWriter<byte> _value = new();
    private readonly Utf8JsonWriter _json;
    private readonly Utf8JsonWriter _valueJson;

    public AuditFieldsWriter()
    {
        JsonWriterOptions options = new() { Encoder = Options.Encoder };
        _json = new(_array, options);
        _valueJson = new(_value, options);
    }

    /// <summary>The text of a value the way the audit writes it.</summary>
    public static string Serialize<TValue>(TValue value) => JsonSerializer.Serialize(value, Options);

    public string Write(IEnumerable<(string Name, string? Part, AuditDifference Difference)> changes)
    {
        _array.ResetWrittenCount();
        _json.Reset();
        _json.WriteStartArray();
        foreach (var (name, part, difference) in changes)
        {
            _json.WriteStartObject();
            _json.WriteString("code", name);
            if (part is not null)
                _json.WriteString("part", part);

            WriteValues(difference);
            _json.WriteEndObject();
        }

        _json.WriteEndArray();
        _json.Flush();
        return Encoding.UTF8.GetString(_array.WrittenSpan);
    }

    public void Dispose()
    {
        _json.Dispose();
        _valueJson.Dispose();
    }

    private void WriteValues(AuditDifference difference)
    {
        if (difference.Field.Treatment != AuditTreatment.Kept)
        {
            _json.WriteString("hidden", Naming.SnakeCase(difference.Field.Treatment.ToString()));
            return;
        }

        _value.ResetWrittenCount();
        var before = Append(difference.Field.Column, difference.Before);
        var after = Append(difference.Field.Column, difference.After);
        if (before > AuditReader.MaxValueBytes || after > AuditReader.MaxValueBytes)
        {
            _json.WriteString("hidden", LongValue);
            return;
        }

        WriteValue("before", _value.WrittenSpan[..before]);
        WriteValue("after", _value.WrittenSpan[before..]);
    }

    private void WriteValue(string name, ReadOnlySpan<byte> value)
    {
        if (value.IsEmpty)
            return;

        _json.WritePropertyName(name);
        _json.WriteRawValue(value, skipInputValidation: true);
    }

    /// <summary>Writes a value after the one before it, and says how long it is: nothing for one there is not.</summary>
    private int Append(IReadOnlyProperty column, object? stored)
    {
        if (stored is null)
            return 0;

        var start = _value.WrittenCount;
        _valueJson.Reset();
        // A text in several languages is stored as JSON already, with every letter that is not English escaped.
        if (
            stored is string text
            && (column.ClrType == typeof(LocalizedText) || column.ClrType == typeof(TranslatedText))
        )
            JsonSerializer.Serialize(_valueJson, JsonSerializer.Deserialize<JsonElement>(text), Options);
        else
            JsonSerializer.Serialize(_valueJson, stored, stored.GetType(), Options);

        return _value.WrittenCount - start;
    }
}
