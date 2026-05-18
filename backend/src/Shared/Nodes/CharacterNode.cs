using System;
using AdventureGraph.Shared.Models.Character;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class CharacterNode : Node
    {
        [Property] public Property<Character> Data => GetProperty<Character>();
        [Outs] public Connections<Character> Out => GetConnections<Character>();

        public override string DefaultTitle => "Character";

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Out")
                return ResolveCharacter(context);
            return GetDefaultPortValue(portName, portIndex);
        }

        private Character ResolveCharacter(GraphExecutionContext context)
        {
            Character character = null;
            string charId = null;
            string activeNodeId = null;

            // Priority 1: Entity.Properties holds the raw value from graph JSON / project overrides.
            // ApplyProperties can't convert a string ID into Property<Character>.Value (it becomes null),
            // so we read the raw ID directly from the entity properties.
            if (Entity?.Properties != null && Entity.Properties.TryGetValue("Data", out var entityRaw))
            {
                if (entityRaw is string es) charId = es;
                else if (entityRaw is System.Text.Json.JsonElement eje)
                {
                    if (eje.ValueKind == System.Text.Json.JsonValueKind.String)
                        charId = eje.GetString();
                    else if (eje.ValueKind == System.Text.Json.JsonValueKind.Object)
                    {
                        if (eje.TryGetProperty("characterId", out var cid))
                        {
                            charId = cid.GetString();
                        }
                        if (eje.TryGetProperty("activeNodeId", out var aid))
                        {
                            activeNodeId = aid.GetString();
                        }
                        if (string.IsNullOrEmpty(charId))
                        {
                            // Only try deserializing full Character if no characterId wrapper
                            try { character = System.Text.Json.JsonSerializer.Deserialize<Character>(eje.GetRawText()); }
                            catch { }
                        }
                    }
                }
                else if (entityRaw is Character ec)
                {
                    character = ec;
                }
            }

            // Priority 2: fallback to Property<Character>.Value (in case a full Character object was set)
            if (character == null && string.IsNullOrEmpty(charId))
            {
                var propRaw = (object)Data.Value;
                if (propRaw is Character pc) character = pc;
                else if (propRaw is string ps) charId = ps;
                else if (propRaw is System.Text.Json.JsonElement pje && pje.ValueKind == System.Text.Json.JsonValueKind.String)
                    charId = pje.GetString();
            }

            // Load by ID if we have one but no Character object yet
            if (character == null && !string.IsNullOrEmpty(charId) && context?.CharacterService != null)
            {
                var method = context.CharacterService.GetType().GetMethod("GetCharacterById");
                if (method != null)
                {
                    var task = (System.Threading.Tasks.Task)method.Invoke(context.CharacterService, new object[] { charId });
                    task.GetAwaiter().GetResult();
                    var resultProp = task.GetType().GetProperty("Result");
                    character = resultProp?.GetValue(task) as Character;
                }
            }

            // Apply the graph-level activeNodeId override if one was selected in the editor
            if (character != null && !string.IsNullOrEmpty(activeNodeId))
            {
                character.CharacterActiveNodeId = activeNodeId;
            }

            Console.WriteLine($"[CharacterNode] ResolveCharacter charId='{charId ?? "null"}' activeNodeId='{activeNodeId ?? "null"}' result={(character != null ? $"Character({character.Id}, {character.Name}, activeNodeId={character.CharacterActiveNodeId})" : "null")}");
            return character;
        }
    }
}
