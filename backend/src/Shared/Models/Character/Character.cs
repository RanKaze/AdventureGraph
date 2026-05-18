using System.Collections.Generic;
using System.Text.Json.Serialization;
using AdventureGraph.Shared.Models.Common;

namespace AdventureGraph.Shared.Models.Character
{
    public class Character
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("prompt")]
        public string Prompt { get; set; }

        [JsonPropertyName("systemPrompt")]
        public string SystemPrompt { get; set; }

        [JsonPropertyName("imageBase64")]
        public string ImageBase64 { get; set; }

        [JsonPropertyName("folder")]
        public string Folder { get; set; }

        [JsonPropertyName("showThinking")]
        public bool ShowThinking { get; set; } = true;

        [JsonPropertyName("temperature")]
        public double? Temperature { get; set; }

        [JsonPropertyName("maxTokens")]
        public int? MaxTokens { get; set; }

        [JsonPropertyName("topP")]
        public double? TopP { get; set; }

        [JsonPropertyName("apiUrl")]
        public string ApiUrl { get; set; }

        [JsonPropertyName("apiKey")]
        public string ApiKey { get; set; }

        [JsonPropertyName("apiModel")]
        public string ApiModel { get; set; }

        [JsonPropertyName("initialized")]
        public bool Initialized { get; set; }

        [JsonPropertyName("characterActiveNodeId")]
        public string CharacterActiveNodeId { get; set; }

        [JsonPropertyName("nodes")]
        public Dictionary<string, CharacterNode> Nodes { get; set; } = new Dictionary<string, CharacterNode>();
    }

    public class CharacterNode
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
        public List<Message> Messages { get; set; } = new List<Message>();
    }
}
