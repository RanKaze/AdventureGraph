using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AdventureGraph.Shared.Models.Common
{
    [JsonConverter(typeof(PathJsonConverter))]
    public class Path
    {
        public string Value { get; set; }

        public Path() { }

        public Path(string value)
        {
            Value = value;
        }

        public static implicit operator Path(string value) => new Path(value);
        public static implicit operator string(Path path) => path?.Value;

        public override string ToString() => Value ?? "";
    }

    public class PathJsonConverter : JsonConverter<Path>
    {
        public override Path Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
                return new Path(reader.GetString());
            if (reader.TokenType == JsonTokenType.Null)
                return null;
            // Fallback: try reading as object { value: "..." }
            using var doc = JsonDocument.ParseValue(ref reader);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("value", out var valProp))
                return new Path(valProp.GetString());
            return null;
        }

        public override void Write(Utf8JsonWriter writer, Path value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value?.Value);
        }
    }
}
