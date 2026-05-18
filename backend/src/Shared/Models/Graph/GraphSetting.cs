using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AdventureGraph.Shared.Models.Graph
{
    public class GraphParameter
    {
        [JsonPropertyName("nodeId")]
        public string NodeId { get; set; }

        [JsonPropertyName("nodeTitle")]
        public string NodeTitle { get; set; }

        [JsonPropertyName("attrName")]
        public string AttrName { get; set; }

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; }

        [JsonPropertyName("type")]
        public string Type { get; set; }

        [JsonPropertyName("value")]
        public object Value { get; set; }

        [JsonPropertyName("fields")]
        public List<NestedField> Fields { get; set; }

        [JsonPropertyName("isEnum")]
        public bool IsEnum { get; set; }

        [JsonPropertyName("enumValues")]
        public List<string> EnumValues { get; set; }

        [JsonPropertyName("isEnumerableString")]
        public bool IsEnumerableString { get; set; }
    }

    public class GraphSetting
    {
        [JsonPropertyName("graphNodes")]
        public Dictionary<string, GraphNodeEntity> GraphNodes { get; set; } = new Dictionary<string, GraphNodeEntity>();

        [JsonPropertyName("graphEdges")]
        public List<GraphEdgeEntity> GraphEdges { get; set; } = new List<GraphEdgeEntity>();

        [JsonPropertyName("graphParameters")]
        public List<GraphParameter> GraphParameters { get; set; } = new List<GraphParameter>();

        [JsonPropertyName("graphParameterOrder")]
        public List<string> GraphParameterOrder { get; set; } = new List<string>();
    }

    public class GraphNodeEntity
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("type")]
        public string Type { get; set; }

        [JsonPropertyName("title")]
        public string Title { get; set; }

        [JsonPropertyName("x")]
        public double X { get; set; }

        [JsonPropertyName("y")]
        public double Y { get; set; }

        [JsonPropertyName("width")]
        public double Width { get; set; } = 160;

        [JsonPropertyName("height")]
        public double Height { get; set; } = 80;

        [JsonPropertyName("shape")]
        public string Shape { get; set; } = "round";

        [JsonPropertyName("propertyAttributes")]
        public List<PropertyAttribute> PropertyAttributes { get; set; } = new List<PropertyAttribute>();

        [JsonPropertyName("properties")]
        public Dictionary<string, object> Properties { get; set; } = new Dictionary<string, object>();

        [JsonPropertyName("dynamicPorts")]
        public List<GraphPortData> DynamicPorts { get; set; } = new List<GraphPortData>();
    }

    public class GraphPortData
    {
        [JsonPropertyName("portName")]
        public string PortName { get; set; }

        [JsonPropertyName("portIndex")]
        public int PortIndex { get; set; } = 0;

        [JsonPropertyName("direction")]
        public string Direction { get; set; }

        [JsonPropertyName("capacity")]
        public string Capacity { get; set; }

        [JsonPropertyName("portType")]
        public string PortType { get; set; }
    }

    public class NestedField
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; }

        [JsonPropertyName("type")]
        public string Type { get; set; }

        [JsonPropertyName("defaultValue")]
        public object DefaultValue { get; set; }

        [JsonPropertyName("isEnum")]
        public bool IsEnum { get; set; }

        [JsonPropertyName("enumValues")]
        public List<string> EnumValues { get; set; }

        [JsonPropertyName("isEnumerableString")]
        public bool IsEnumerableString { get; set; }

        [JsonPropertyName("fields")]
        public List<NestedField> Fields { get; set; }
    }

    public class PropertyAttribute
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; }

        [JsonPropertyName("type")]
        public string Type { get; set; }

        [JsonPropertyName("defaultValue")]
        public object DefaultValue { get; set; }

        [JsonPropertyName("isEnum")]
        public bool IsEnum { get; set; }

        [JsonPropertyName("enumValues")]
        public List<string> EnumValues { get; set; }

        [JsonPropertyName("isEnumerableString")]
        public bool IsEnumerableString { get; set; }

        [JsonPropertyName("baseTypes")]
        public List<string> BaseTypes { get; set; } = new List<string>();

        [JsonPropertyName("fields")]
        public List<NestedField> Fields { get; set; }
    }

    public class GraphEdgeEntity
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("outputPortNodeId")]
        public string OutputPortNodeId { get; set; }

        [JsonPropertyName("outputPortIndex")]
        public int OutputPortIndex { get; set; }

        [JsonPropertyName("inputPortNodeId")]
        public string InputPortNodeId { get; set; }

        [JsonPropertyName("inputPortIndex")]
        public int InputPortIndex { get; set; }

        [JsonPropertyName("sourceHandle")]
        public string SourceHandle { get; set; }

        [JsonPropertyName("targetHandle")]
        public string TargetHandle { get; set; }
    }
}
