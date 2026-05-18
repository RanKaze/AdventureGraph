using System;
using System.Collections.Generic;

namespace AdventureGraph.Shared.Nodes.Core
{
    public class PortInfo
    {
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public string Type { get; set; } // "in" | "out"
        public bool IsArray { get; set; }
        public string PortType { get; set; } // C# type name, e.g. "string"
        public List<string> BaseTypes { get; set; } = new List<string>();
        [System.Text.Json.Serialization.JsonIgnore]
        public System.Type ClrType { get; set; }
    }
}
