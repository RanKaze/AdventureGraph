namespace AdventureGraph.Shared.Models.Common
{
    /// <summary>Test complex type for nested property editor demonstration.</summary>
    public class TestSubType
    {
        public int SubInt { get; set; }
        public string SubString { get; set; } = "";
    }

    /// <summary>Test complex type with nested fields.</summary>
    public class TestComplexType
    {
        public int T0 { get; set; }
        public string T1 { get; set; } = "";
        public bool T2 { get; set; }
        public TestSubType Nested { get; set; } = new TestSubType();
    }
}
