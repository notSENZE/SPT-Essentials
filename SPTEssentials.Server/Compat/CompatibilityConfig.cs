using System.Text.Json;
using System.Text.Json.Serialization;

namespace SPTEssentials.Server.Compat;

internal sealed class CompatibilityConfig
{
    [JsonPropertyName("rules")]
    public List<CompatibilityRule?> Rules { get; init; } = [];
}

internal sealed class CompatibilityRule
{
    [JsonPropertyName("TARGET-TPL")]
    [JsonConverter(typeof(StringOrArrayJsonConverter))]
    public List<string> TargetTpls { get; init; } = [];

    [JsonPropertyName("ALLOWED_TPLS")]
    public List<string> AllowedTpls { get; init; } = [];

    [JsonPropertyName("GRID_INDEXES")]
    public List<int>? GridIndexes { get; init; }

    [JsonPropertyName("SLOT_NAMES")]
    public List<string>? SlotNames { get; init; }

    [JsonPropertyName("SLOT_RULES")]
    public List<CompatibilitySlotRule?>? SlotRules { get; init; }

    [JsonPropertyName("REPLACE")]
    public bool Replace { get; init; }
}

internal sealed class StringOrArrayJsonConverter : JsonConverter<List<string>>
{
    public override List<string> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return [];
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            return [reader.GetString() ?? string.Empty];
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected a string or an array of strings.");
        }

        var values = new List<string>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType != JsonTokenType.String)
            {
                throw new JsonException("TARGET-TPL arrays can only contain strings.");
            }

            values.Add(reader.GetString() ?? string.Empty);
        }

        return values;
    }

    public override void Write(
        Utf8JsonWriter writer,
        List<string> value,
        JsonSerializerOptions options)
    {
        if (value.Count == 1)
        {
            writer.WriteStringValue(value[0]);
            return;
        }

        writer.WriteStartArray();
        foreach (var entry in value)
        {
            writer.WriteStringValue(entry);
        }

        writer.WriteEndArray();
    }
}

internal sealed class CompatibilitySlotRule
{
    [JsonPropertyName("ALLOWED_TPLS")]
    public List<string> AllowedTpls { get; init; } = [];

    [JsonPropertyName("SLOT_NAMES")]
    public List<string> SlotNames { get; init; } = [];
}

internal sealed class CompatibilityReport
{
    public int Files { get; set; }
    public int Rules { get; set; }
    public int InvalidRules { get; set; }
    public int MissingTargets { get; set; }
    public int MissingAllowedTemplates { get; set; }
    public int FiltersTouched { get; set; }
    public int EntriesAdded { get; set; }
    public int EntriesReplaced { get; set; }
}
