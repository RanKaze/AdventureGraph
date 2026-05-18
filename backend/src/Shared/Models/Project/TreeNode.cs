using System.Collections.Generic;
using System.Text.Json.Serialization;
using AdventureGraph.Shared.Models.Common;

namespace AdventureGraph.Shared.Models.Project
{
    public class TreeNode
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("parentId")]
        public string ParentId { get; set; }

        [JsonPropertyName("label")]
        public string Label { get; set; }

        [JsonPropertyName("createdAt")]
        public long CreatedAt { get; set; }

        [JsonPropertyName("userMessage")]
        public string UserMessage { get; set; }

        [JsonPropertyName("messages")]
        public List<Message> Messages { get; set; }

        [JsonPropertyName("bubbles")]
        public List<BubbleData> Bubbles { get; set; }

        [JsonPropertyName("contexts")]
        public Dictionary<string, string> Contexts { get; set; } = new Dictionary<string, string>();
    }

    public class BubbleData
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("role")]
        public Nodes.Core.Role Role { get; set; }

        [JsonPropertyName("content")]
        public string Content { get; set; }

        [JsonPropertyName("createdAt")]
        public long CreatedAt { get; set; }
    }
}
