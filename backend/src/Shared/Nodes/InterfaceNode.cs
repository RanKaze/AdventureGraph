using System.Collections.Generic;

namespace AdventureGraph.Shared.Nodes
{
    /// <summary>
    /// Interface field type for Project-mode input UI.
    /// </summary>
    public enum InterfaceFieldType
    {
        Text,
        Select
    }

    /// <summary>
    /// A single option for Select-type interface fields.
    /// </summary>
    public class InterfaceFieldOption
    {
        public string Value { get; set; }
        public string Label { get; set; }
    }

    /// <summary>
    /// Definition of an input field for interface parameter blocks.
    /// </summary>
    public class InterfaceFieldDefinition
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public InterfaceFieldType Type { get; set; }
        public string DefaultValue { get; set; }
        public List<InterfaceFieldOption> Options { get; set; } = new List<InterfaceFieldOption>();
    }
}
