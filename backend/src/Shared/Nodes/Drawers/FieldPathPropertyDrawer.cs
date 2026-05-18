using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes.Drawers
{
    [CustomPropertyDrawer(typeof(FieldPath))]
    public class FieldPathPropertyDrawer : PropertyDrawer
    {
        public override object GetDefaultValue() => new FieldPath();
    }
}
