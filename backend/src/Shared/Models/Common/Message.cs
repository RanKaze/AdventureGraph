using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AdventureGraph.Shared.Models.Common
{
    public class Message
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("role")]
        public string Role { get; set; }

        [JsonPropertyName("content")]
        public string Content { get; set; }

        [JsonPropertyName("reasoning")]
        public string Reasoning { get; set; }

        [JsonPropertyName("characterId")]
        public string CharacterId { get; set; }

        [JsonPropertyName("blocks")]
        public List<StringBlock> Blocks { get; set; }
    }
}
