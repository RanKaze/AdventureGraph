using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AdventureGraph.Shared.Models.Project
{
    public class ProjectData
    {
        [JsonPropertyName("rootId")]
        public string RootId { get; set; }

        [JsonPropertyName("projectActiveNodeId")]
        public string ProjectActiveNodeId { get; set; }

        [JsonPropertyName("project_settings")]
        public ProjectSettings ProjectSettings { get; set; }

        [JsonPropertyName("nodes")]
        public Dictionary<string, TreeNode> Nodes { get; set; }
    }
}
