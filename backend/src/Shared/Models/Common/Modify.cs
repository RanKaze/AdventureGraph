using System.Text.Json.Serialization;

namespace AdventureGraph.Shared.Models.Common
{
    public class Modify
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("content")]
        public string Content { get; set; }

        [JsonPropertyName("timestamp")]
        public long Timestamp { get; set; }

        [JsonPropertyName("diffType")]
        public string DiffType { get; set; }

        [JsonPropertyName("color")]
        public string Color { get; set; }

        [JsonPropertyName("blockIndex")]
        public int BlockIndex { get; set; }
    }
}
