using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class MessageInsertNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> In => GetConnection<Execution>();
        [Property] public Property<Role> Role => GetProperty<Role>();
        [In] public Connection<StreamHandle> Stream => GetConnection<StreamHandle>();
        [Property] public Property<string> Content => GetProperty<string>();
        [Outs] public Connections<Execution> Out => GetConnections<Execution>();

        public override string DefaultTitle => "Message Insert";

        public async Task OnExecuteAsync(GraphExecutionContext ctx)
        {
            Console.WriteLine($"[MessageInsert] === START");
            if (ctx.AppendMessageAsync == null
                || ctx.ProjectData == null || string.IsNullOrEmpty(ctx.ProjectData.ProjectActiveNodeId))
            {
                Console.WriteLine($"[MessageInsert] FAIL: missing services or activeNodeId");
                return;
            }

            var projectName = ctx.Variables.TryGetValue("project_name", out var pn) ? pn?.ToString() ?? "" : "";
            Console.WriteLine($"[MessageInsert] projectName={projectName} activeNodeId={ctx.ProjectData.ProjectActiveNodeId}");

            if (string.IsNullOrEmpty(projectName))
            {
                Console.WriteLine($"[MessageInsert] FAIL: no projectName");
                return;
            }

            var streamHandle = Stream.Value;
            var role = Role.Value.ToString().ToLower();
            var propContent = Content.Value ?? "";

            // Track already-saved segments to avoid duplicate persistence during replay.
            var savedSegments = new HashSet<string>();

            // Subscribe to OnBubble so tool-call / tool-result info is also persisted as messages.
            // Subscribe to OnSegmentFinish so each conversation segment is persisted separately.
            if (streamHandle != null)
            {
                streamHandle.Subscribe(
                    onStream: _ => { },
                    onFinish: () => Task.CompletedTask,
                    onBubble: async bubble =>
                    {
                        try
                        {
                            Console.WriteLine($"[MessageInsert] onBubble saving tool message, role={bubble.Role}");
                            await ctx.AppendMessageAsync(
                                projectName,
                                ctx.ProjectData.ProjectActiveNodeId,
                                bubble.Role.ToString().ToLower(),
                                bubble.Content,
                                ctx.CancellationToken);
                            Console.WriteLine($"[MessageInsert] onBubble tool message saved");
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[MessageInsert] onBubble error: {ex.Message}");
                        }
                    },
                    onSegmentFinish: async content =>
                    {
                        try
                        {
                            var finalContent = content + propContent;
                            Console.WriteLine($"[MessageInsert] onSegmentFinish saving segment, role={role}, contentLen={finalContent.Length}");

                            // Avoid duplicates from replay
                            if (!savedSegments.Contains(content))
                            {
                                savedSegments.Add(content);
                                await ctx.AppendMessageAsync(
                                    projectName,
                                    ctx.ProjectData.ProjectActiveNodeId,
                                    role,
                                    finalContent,
                                    ctx.CancellationToken);
                                Console.WriteLine($"[MessageInsert] onSegmentFinish segment saved");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[MessageInsert] onSegmentFinish error: {ex.Message}");
                        }
                    }
                );
            }
            else
            {
                // No stream: save static content directly
                var content = propContent;
                Console.WriteLine($"[MessageInsert] role={role} contentLen={content.Length}");
                await ctx.AppendMessageAsync(projectName, ctx.ProjectData.ProjectActiveNodeId, role, content, ctx.CancellationToken);
                Console.WriteLine($"[MessageInsert] AppendMessage done");
            }

            await Out.Execute();
            Console.WriteLine($"[MessageInsert] === DONE");
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
