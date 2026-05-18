using System.Text.Json.Serialization;

namespace AdventureGraph.Shared.Nodes
{
    /// <summary>
    /// Represents a dotted field path used by GetNode to select a nested member.
    /// E.g. "Name", "Address.City".
    /// </summary>
    public class FieldPath
    {
        [JsonPropertyName("path")]
        public string Path { get; set; } = "";
    }
}
