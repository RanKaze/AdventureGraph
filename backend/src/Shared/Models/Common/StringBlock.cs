using System.Text.Json.Serialization;

namespace AdventureGraph.Shared.Models.Common
{
    public class StringBlock
    {
        [JsonPropertyName("text")]
        public string Text { get; set; }

        [JsonPropertyName("modify")]
        public Modify Modify { get; set; }
    }
}
