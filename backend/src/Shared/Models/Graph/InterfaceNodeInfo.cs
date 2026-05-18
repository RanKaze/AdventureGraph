using System.Collections.Generic;
using AdventureGraph.Shared.Nodes;

namespace AdventureGraph.Shared.Models.Graph
{
    /// <summary>
    /// DTO representing an InterfaceNode discovered in a graph.
    /// Used by the frontend to render input blocks in Project mode.
    /// </summary>
    public class InterfaceNodeInfo
    {
        public string NodeId { get; set; }
        public string NodeType { get; set; }
        public string DisplayText { get; set; }
        public List<InterfaceFieldDefinition> Fields { get; set; } = new List<InterfaceFieldDefinition>();
    }
}
