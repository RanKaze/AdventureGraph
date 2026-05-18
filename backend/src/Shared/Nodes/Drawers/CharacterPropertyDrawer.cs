using AdventureGraph.Shared.Models.Character;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes.Drawers
{
    [CustomPropertyDrawer(typeof(Character))]
    public class CharacterPropertyDrawer : PropertyDrawer { }
}
