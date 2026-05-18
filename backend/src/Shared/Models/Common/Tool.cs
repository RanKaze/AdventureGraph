namespace AdventureGraph.Shared.Models.Common
{
    public class Tool
    {
        public string Name { get; set; }
        public string Description { get; set; }

        public Tool() { }

        public Tool(string name, string description)
        {
            Name = name;
            Description = description;
        }

        public override string ToString() => $"Tool({Name})";
    }
}
