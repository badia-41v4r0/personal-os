using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PersonalOS.Core;

/// <summary>Un valor JSON cualquiera, para las partes de la API cuya forma cambia (cargas de eventos, acciones…).</summary>
[JsonConverter(typeof(JsonAnyConverter))]
public sealed class JsonAny
{
    private readonly JsonElement _e;

    public JsonAny(JsonElement e) => _e = e;

    public JsonValueKind Kind => _e.ValueKind;

    public JsonAny? this[string key]
    {
        get
        {
            if (_e.ValueKind == JsonValueKind.Object && _e.TryGetProperty(key, out var v)) return new JsonAny(v);
            return null;
        }
    }

    public string? StringValue => _e.ValueKind switch
    {
        JsonValueKind.String => _e.GetString(),
        JsonValueKind.Number => NumberText(_e),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => null,
    };

    public double? DoubleValue => _e.ValueKind switch
    {
        JsonValueKind.Number => _e.GetDouble(),
        JsonValueKind.String when double.TryParse(_e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
        _ => null,
    };

    public int? IntValue
    {
        get
        {
            var d = DoubleValue;
            if (d is null || double.IsNaN(d.Value) || double.IsInfinity(d.Value) || Math.Abs(d.Value) >= 1e15) return null;
            return (int)d.Value;
        }
    }

    public bool? BoolValue => _e.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    public IReadOnlyList<JsonAny>? ArrayValue =>
        _e.ValueKind == JsonValueKind.Array ? _e.EnumerateArray().Select(x => new JsonAny(x)).ToList() : null;

    public IReadOnlyDictionary<string, JsonAny>? ObjectValue =>
        _e.ValueKind == JsonValueKind.Object ? _e.EnumerateObject().ToDictionary(p => p.Name, p => new JsonAny(p.Value)) : null;

    /// <summary>Texto corto y legible para enseñar el valor en una lista (sin llaves ni comillas).</summary>
    public string Resumen
    {
        get
        {
            switch (_e.ValueKind)
            {
                case JsonValueKind.String:
                case JsonValueKind.Number:
                case JsonValueKind.True:
                case JsonValueKind.False:
                    return StringValue ?? "";
                case JsonValueKind.Array:
                    return string.Join(", ", ArrayValue!.Select(x => x.Resumen).Where(s => s.Length > 0));
                case JsonValueKind.Object:
                    return string.Join(" · ", ObjectValue!.OrderBy(p => p.Key, StringComparer.Ordinal)
                        .Select(p => (p.Key, V: p.Value.Resumen)).Where(p => p.V.Length > 0).Select(p => $"{p.Key}: {p.V}"));
                default:
                    return "";
            }
        }
    }

    private static string NumberText(JsonElement e)
    {
        var d = e.GetDouble();
        return Math.Round(d) == d && Math.Abs(d) < 1e15
            ? ((long)d).ToString(CultureInfo.InvariantCulture)
            : d.ToString("R", CultureInfo.InvariantCulture);
    }

    public override string ToString() => _e.GetRawText();
}

public sealed class JsonAnyConverter : JsonConverter<JsonAny>
{
    public override JsonAny Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        return new JsonAny(doc.RootElement.Clone());
    }

    public override void Write(Utf8JsonWriter writer, JsonAny value, JsonSerializerOptions options) =>
        writer.WriteRawValue(value.ToString());
}
