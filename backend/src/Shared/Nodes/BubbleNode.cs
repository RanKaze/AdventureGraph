using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AdventureGraph.Shared.Nodes.Core;
using Role = AdventureGraph.Shared.Nodes.Core.Role;

namespace AdventureGraph.Shared.Nodes
{
    public class BubbleNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> In => GetConnection<Execution>();
        [In] public Connection<StreamHandle> Stream => GetConnection<StreamHandle>();
        [Outs] public Connections<Execution> Out => GetConnections<Execution>();

        [Property] public Property<Role> Role => GetProperty<Role>();
        [Property] public Property<string> Content => GetProperty<string>();
        [Property] public Property<string> Name => GetProperty<string>();

        public override string DefaultTitle => "Bubble";

        public async Task OnExecuteAsync(GraphExecutionContext ctx)
        {
            Console.WriteLine($"[BubbleNode] == START executing, nodeId={Entity?.Id}");

            if (ctx.ProjectData != null
                && !string.IsNullOrEmpty(ctx.ProjectData.ProjectActiveNodeId)
                && !string.IsNullOrEmpty(ctx.ProjectData.RootId)
                && ctx.ProjectData.ProjectActiveNodeId == ctx.ProjectData.RootId)
            {
                var errMsg = "不能在根节点上使用气泡节点";
                await ctx.StreamAsync("node_error", new { nodeId = Entity?.Id, error = errMsg });
                throw new InvalidOperationException(errMsg);
            }

            var name = Name.Value ?? "";
            var role = Role.Value;
            var propContent = Content.Value ?? "";

            var streamHandle = Stream.Value;
            var hasStream = streamHandle != null;

            if (hasStream)
            {
                // Track already-saved segments to avoid duplicate persistence during replay.
                var savedSegments = new HashSet<string>();

                // Current active segment bubble ID
                var segmentBubbleId = System.Guid.NewGuid().ToString("N").Substring(0, 8);
                var initialContent = streamHandle.Content + propContent;

                // Immediately create the first segment bubble so the user sees it right away.
                await ctx.StreamAsync("bubble", new
                {
                    nodeId = Entity?.Id,
                    bubbleId = segmentBubbleId,
                    name,
                    role,
                    content = initialContent,
                });
                Console.WriteLine($"[BubbleNode] initial segment bubble sent, bubbleId={segmentBubbleId}, contentLen={initialContent.Length}");

                // Subscribe to stream updates but NEVER block downstream execution.
                streamHandle.Subscribe(
                    onStream: chunk =>
                    {
                        var liveContent = streamHandle.Content + propContent;
                        _ = ctx.StreamAsync("bubble", new
                        {
                            nodeId = Entity?.Id,
                            bubbleId = segmentBubbleId,
                            name,
                            role,
                            content = liveContent,
                        });
                    },
                    onFinish: () => Task.CompletedTask, // segments are handled by onSegmentFinish
                    onBubble: async bubble =>
                    {
                        try
                        {
                            Console.WriteLine($"[BubbleNode] onBubble received, bubbleId={bubble.BubbleId}, name={bubble.Name}");

                            // Send SSE so frontend shows it immediately
                            await ctx.StreamAsync("bubble", new
                            {
                                nodeId = Entity?.Id,
                                bubbleId = bubble.BubbleId,
                                name = bubble.Name,
                                role = bubble.Role,
                                content = bubble.Content,
                            });

                            // Persist the extra bubble
                            if (ctx.SaveBubbleAsync != null && ctx.ProjectData != null
                                && !string.IsNullOrEmpty(ctx.ProjectData.ProjectActiveNodeId))
                            {
                                var projectName = ctx.Variables.TryGetValue("project_name", out var pn) ? pn?.ToString() ?? "" : "";
                                if (!string.IsNullOrEmpty(projectName))
                                {
                                    Console.WriteLine($"[BubbleNode] onBubble calling SaveBubbleAsync for project={projectName}, nodeId={ctx.ProjectData.ProjectActiveNodeId}");
                                    await ctx.SaveBubbleAsync(projectName, ctx.ProjectData.ProjectActiveNodeId,
                                        bubble.BubbleId, bubble.Name, bubble.Role, bubble.Content, ctx.CancellationToken);
                                    Console.WriteLine($"[BubbleNode] onBubble SaveBubbleAsync DONE");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[BubbleNode] onBubble error: {ex.Message}");
                        }
                    },
                    onSegmentFinish: async content =>
                    {
                        try
                        {
                            var finalContent = content + propContent;
                            Console.WriteLine($"[BubbleNode] onSegmentFinish segmentBubbleId={segmentBubbleId}, finalLen={finalContent.Length}");

                            // Send final SSE for this segment
                            await ctx.StreamAsync("bubble", new
                            {
                                nodeId = Entity?.Id,
                                bubbleId = segmentBubbleId,
                                name,
                                role,
                                content = finalContent,
                            });

                            // Persist the segment bubble (avoid duplicates from replay)
                            if (!savedSegments.Contains(content))
                            {
                                savedSegments.Add(content);
                                if (ctx.SaveBubbleAsync != null && ctx.ProjectData != null
                                    && !string.IsNullOrEmpty(ctx.ProjectData.ProjectActiveNodeId))
                                {
                                    var projectName = ctx.Variables.TryGetValue("project_name", out var pn) ? pn?.ToString() ?? "" : "";
                                    if (!string.IsNullOrEmpty(projectName))
                                    {
                                        Console.WriteLine($"[BubbleNode] onSegmentFinish calling SaveBubbleAsync for project={projectName}, nodeId={ctx.ProjectData.ProjectActiveNodeId}");
                                        await ctx.SaveBubbleAsync(projectName, ctx.ProjectData.ProjectActiveNodeId,
                                            segmentBubbleId, name, role, finalContent, ctx.CancellationToken);
                                        Console.WriteLine($"[BubbleNode] onSegmentFinish SaveBubbleAsync DONE");
                                    }
                                }
                            }

                            // Start a new segment bubble if the stream hasn't finished yet
                            if (!streamHandle.Finished)
                            {
                                segmentBubbleId = System.Guid.NewGuid().ToString("N").Substring(0, 8);
                                _ = ctx.StreamAsync("bubble", new
                                {
                                    nodeId = Entity?.Id,
                                    bubbleId = segmentBubbleId,
                                    name,
                                    role,
                                    content = propContent,
                                });
                                Console.WriteLine($"[BubbleNode] new segment bubble started, bubbleId={segmentBubbleId}");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[BubbleNode] onSegmentFinish error: {ex.Message}");
                        }
                    }
                );
            }
            else
            {
                // No stream: single bubble
                var bubbleId = System.Guid.NewGuid().ToString("N").Substring(0, 8);
                var content = propContent;

                await ctx.StreamAsync("bubble", new
                {
                    nodeId = Entity?.Id,
                    bubbleId,
                    name,
                    role,
                    content,
                });

                if (ctx.SaveBubbleAsync != null && ctx.ProjectData != null
                    && !string.IsNullOrEmpty(ctx.ProjectData.ProjectActiveNodeId))
                {
                    var projectName = ctx.Variables.TryGetValue("project_name", out var pn) ? pn?.ToString() ?? "" : "";
                    if (!string.IsNullOrEmpty(projectName))
                    {
                        Console.WriteLine($"[BubbleNode] calling SaveBubbleAsync for project={projectName}, nodeId={ctx.ProjectData.ProjectActiveNodeId}");
                        await ctx.SaveBubbleAsync(projectName, ctx.ProjectData.ProjectActiveNodeId,
                            bubbleId, name, role, content, ctx.CancellationToken);
                        Console.WriteLine($"[BubbleNode] SaveBubbleAsync DONE");
                    }
                }
            }

            // Always execute downstream immediately — never wait for the stream to finish.
            await Out.Execute();
            Console.WriteLine($"[BubbleNode] == END executing");
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
