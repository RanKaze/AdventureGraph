using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AdventureGraph.Shared.Models.Project
{
    public class ProjectSettings
    {
        [JsonPropertyName("anchorNodes")]
        public Dictionary<string, string> AnchorNodes { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// Project Graph Runtime System:
        /// The name of the graph selected for runtime use in this project.
        /// This references a graph definition created in the Graph Authoring System.
        /// </summary>
        [JsonPropertyName("projectGraph")]
        public string ProjectGraph { get; set; }

        /// <summary>
        /// Project Graph Runtime System:
        /// Project-specific parameter value overrides for the selected graph.
        /// Key format: "nodeId|attrName". Values override the graph's default parameter values.
        /// </summary>
        [JsonPropertyName("graphParameterValues")]
        public Dictionary<string, object> GraphParameterValues { get; set; } = new Dictionary<string, object>();

        /// <summary>
        /// Project Graph Runtime System:
        /// Project-specific display name overrides for graph parameters.
        /// Key format: "nodeId|attrName". Values override the graph's default display names.
        /// </summary>
        [JsonPropertyName("graphParameterDisplayNames")]
        public Dictionary<string, string> GraphParameterDisplayNames { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// Project Graph Runtime System:
        /// Project-specific input height overrides for graph parameters.
        /// Key format: "nodeId|attrName". Values specify the textarea height in pixels.
        /// </summary>
        [JsonPropertyName("graphParameterInputHeights")]
        public Dictionary<string, int> GraphParameterInputHeights { get; set; } = new Dictionary<string, int>();

    }
}
