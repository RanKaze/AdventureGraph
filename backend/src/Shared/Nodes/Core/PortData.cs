using System;

namespace AdventureGraph.Shared.Nodes.Core
{
    public enum PortDirection
    {
        Input,
        Output
    }

    public enum PortCapacity
    {
        Single,
        Multi
    }

    public class PortData
    {
        public string PortName { get; set; }
        public int PortIndex { get; set; } = 0;
        public PortDirection Direction { get; set; }
        public PortCapacity Capacity { get; set; }
        public Type PortType { get; set; }
    }
}
