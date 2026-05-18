using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AdventureGraph.Shared.Models.Character;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class CharacterInsertNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> In => GetConnection<Execution>();
        [In] public Connection<Character> Character => GetConnection<Character>();
        [Property] public Property<Role> Role => GetProperty<Role>();
        [In] public Connection<StreamHandle> Stream => GetConnection<StreamHandle>();
        [Property] public Property<string> Content => GetProperty<string>();
        [Outs] public Connections<Execution> Out => GetConnections<Execution>();

        public override string DefaultTitle => "Character Insert";

        public async Task OnExecuteAsync(GraphExecutionContext ctx)
        {
            Console.WriteLine($"[CharacterInsert] === START");
            if (ctx.AppendCharacterAsync == null
                || ctx.ProjectData == null || string.IsNullOrEmpty(ctx.ProjectData.ProjectActiveNodeId))
            {
                Console.WriteLine($"[CharacterInsert] FAIL: missing services or activeNodeId");
                return;
            }

            var projectName = ctx.Variables.TryGetValue("project_name", out var pn) ? pn?.ToString() ?? "" : "";
            Console.WriteLine($"[CharacterInsert] projectName={projectName} activeNodeId={ctx.ProjectData.ProjectActiveNodeId}");

            if (string.IsNullOrEmpty(projectName))
            {
                Console.WriteLine($"[CharacterInsert] FAIL: no projectName");
                return;
            }

            var character = Character.Value;
            var characterId = character?.Id;
            Console.WriteLine($"[CharacterInsert] characterId={characterId ?? "null"}");

            var streamHandle = Stream.Value;
            var role = Role.Value.ToString().ToLower();
            var propContent = Content.Value ?? "";
            var savedSegments = new HashSet<string>();

            if (streamHandle != null)
            {
                streamHandle.Subscribe(
                    onStream: _ => { },
                    onFinish: () => Task.CompletedTask,
                    onBubble: async bubble =>
                    {
                        try
                        {
                            Console.WriteLine($"[CharacterInsert] onBubble saving tool message, role={bubble.Role}");
                            await ctx.AppendCharacterAsync(
                                projectName,
                                ctx.ProjectData.ProjectActiveNodeId,
                                bubble.Role.ToString().ToLower(),
                                bubble.Content,
                                characterId,
                                ctx.CancellationToken);
                            Console.WriteLine($"[CharacterInsert] onBubble tool message saved");
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[CharacterInsert] onBubble error: {ex.Message}");
                        }
                    },
                    onSegmentFinish: async content =>
                    {
                        try
                        {
                            var finalContent = content + propContent;
                            Console.WriteLine($"[CharacterInsert] onSegmentFinish saving segment, role={role}, contentLen={finalContent.Length}");

                            if (!savedSegments.Contains(content))
                            {
                                savedSegments.Add(content);
                                await ctx.AppendCharacterAsync(
                                    projectName,
                                    ctx.ProjectData.ProjectActiveNodeId,
                                    role,
                                    finalContent,
                                    characterId,
                                    ctx.CancellationToken);
                                Console.WriteLine($"[CharacterInsert] onSegmentFinish segment saved");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[CharacterInsert] onSegmentFinish error: {ex.Message}");
                        }
                    }
                );
            }
            else
            {
                var content = propContent;
                Console.WriteLine($"[CharacterInsert] role={role} contentLen={content.Length} characterId={characterId ?? "null"}");
                await ctx.AppendCharacterAsync(projectName, ctx.ProjectData.ProjectActiveNodeId, role, content, characterId, ctx.CancellationToken);
                Console.WriteLine($"[CharacterInsert] AppendMessage done");
            }

            await Out.Execute();
            Console.WriteLine($"[CharacterInsert] === DONE");
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
