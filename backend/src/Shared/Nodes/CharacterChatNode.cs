using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AdventureGraph.Shared.Models.Character;
using AdventureGraph.Shared.Models.Common;
using AdventureGraph.Shared.Nodes.Core;
using LangChain.Providers.OpenAI;
using Path = AdventureGraph.Shared.Models.Common.Path;
using SharedMessage = AdventureGraph.Shared.Models.Common.Message;
using LangChainMessage = LangChain.Providers.Message;
using LangChainChatRequest = LangChain.Providers.ChatRequest;
using MessageRole = LangChain.Providers.MessageRole;

namespace AdventureGraph.Shared.Nodes
{
    public class CharacterChatNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> Execute => GetConnection<Execution>();
        [In] public Connection<Character> Character => GetConnection<Character>();
        [In] public Connection<List<SharedMessage>> Messages => GetConnection<List<SharedMessage>>();
        [In] public Connection<List<Tool>> Tools => GetConnection<List<Tool>>();
        [Property] public Property<List<Path>> FolderPaths => GetProperty<List<Path>>();
        [Outs] public Connections<Execution> OnFinish => GetConnections<Execution>();
        [Outs] public Connections<StreamHandle> Stream => GetConnections<StreamHandle>();

        public override string DefaultTitle => "Character Chat";

        public async Task OnExecuteAsync(GraphExecutionContext ctx)
        {
            var character = Character.Value;
            var incomingMessages = Messages.Value ?? new List<SharedMessage>();
            var tools = Tools.Value ?? new List<Tool>();
            var folderPaths = FolderPaths.Value ?? new List<Path>();

            if (character == null)
            {
                var errHandle = new StreamHandle();
                errHandle.Write("[Error: No character provided]");
                Stream.Value = errHandle;
                await ctx.StreamAsync("node_error", new { nodeId = Entity?.Id, error = "No character provided" });
                await OnFinish.Execute();
                return;
            }

            if (string.IsNullOrEmpty(character.ApiUrl) || string.IsNullOrEmpty(character.ApiKey) || string.IsNullOrEmpty(character.ApiModel))
            {
                var errHandle = new StreamHandle();
                errHandle.Write("[Error: Character API config incomplete]");
                Stream.Value = errHandle;
                await ctx.StreamAsync("node_error", new { nodeId = Entity?.Id, error = "Character API config incomplete" });
                await OnFinish.Execute();
                return;
            }

            await ctx.StreamAsync("node_start", new { nodeId = Entity?.Id, nodeType = Type, name = character.Name });

            var chatMessages = new List<LangChainMessage>();
            if (!string.IsNullOrEmpty(character.SystemPrompt))
                chatMessages.Add(new LangChainMessage(Content: character.SystemPrompt, Role: MessageRole.System));

            foreach (var msg in incomingMessages)
            {
                var role = msg.Role ?? "user";
                var content = msg.Content ?? "";
                switch (role.ToLower())
                {
                    case "system":
                        chatMessages.Add(new LangChainMessage(Content: content, Role: MessageRole.System));
                        break;
                    case "user":
                        chatMessages.Add(new LangChainMessage(Content: content, Role: MessageRole.Human));
                        break;
                    case "assistant":
                        chatMessages.Add(new LangChainMessage(Content: content, Role: MessageRole.Ai));
                        break;
                }
            }

            var streamHandle = new StreamHandle();
            Stream.Value = streamHandle;

            string fullContent = "";
            string fullReasoning = "";

            // Trigger downstream immediately so BubbleNodes can create their bubbles
            // and subscribe to the stream BEFORE the LLM starts streaming.
            await OnFinish.Execute();

            try
            {
                var baseUri = new Uri(character.ApiUrl);
                var provider = new OpenAiProvider(
                    apiKey: character.ApiKey,
                    customEndpoint: baseUri.Host);

                var model = new OpenAiChatModel(provider, character.ApiModel)
                {
                    Settings = new OpenAiChatSettings
                    {
                        Temperature = character.Temperature ?? 0.7,
                        MaxTokens = character.MaxTokens ?? 4096,
                        TopP = character.TopP ?? 1.0,
                        UseStreaming = false,
                    }
                };

                Dictionary<string, Func<string, CancellationToken, Task<string>>>? folderToolCalls = null;
                if (folderPaths.Count > 0)
                {
                    folderToolCalls = RegisterFolderTools(model, folderPaths);
                }

                // Debug: log all messages being sent to LLM
                Console.WriteLine($"[CharacterChatNode] Character={character.Name}, ApiUrl={character.ApiUrl}, Model={character.ApiModel}");
                Console.WriteLine($"[CharacterChatNode] SystemPrompt={character.SystemPrompt}");
                Console.WriteLine($"[CharacterChatNode] Prompt={character.Prompt}");
                Console.WriteLine($"[CharacterChatNode] Message count={chatMessages.Count}");
                for (int i = 0; i < chatMessages.Count; i++)
                {
                    var m = chatMessages[i];
                    Console.WriteLine($"[CharacterChatNode] Msg[{i}] role={m.Role} content={m.Content?.Substring(0, Math.Min(m.Content?.Length ?? 0, 100))}");
                }

                model.PartialResponseGenerated += (_, content) =>
                {
                    fullContent += content;
                    streamHandle.Write(content);
                    // We no longer send token events to the frontend.
                    // BubbleNodes are responsible for creating and updating their own bubbles.
                };

                model.PartialReasoningGenerated += (_, reasoning) =>
                {
                    fullReasoning += reasoning;
                    _ = ctx.StreamAsync("reasoning", new { nodeId = Entity?.Id, content = reasoning });
                };

                var request = new LangChainChatRequest
                {
                    Messages = chatMessages,
                };

                // Tool-call loop: keep calling the LLM until it stops issuing function calls.
                while (true)
                {
                    var response = await model.GenerateAsync(request, cancellationToken: ctx.CancellationToken);

                    var msgList = response.Messages.ToList();
                    LangChainMessage? lastMsg = msgList.Count > 0 ? msgList[msgList.Count - 1] : null;

                    // If the last message is a function call, execute it and feed the result back.
                    if (lastMsg?.Role == MessageRole.FunctionCall &&
                        !string.IsNullOrEmpty(lastMsg.Value.FunctionName) &&
                        folderToolCalls != null)
                    {
                        var parts = lastMsg.Value.FunctionName.Split(':');
                        var toolName = parts[0];
                        var toolId = parts.Length > 1 ? parts[1] : Guid.NewGuid().ToString("N")[..8];

                        // Emit a bubble for the tool call — BubbleNode will display and persist it.
                        streamHandle.Bubble(new BubbleEvent
                        {
                            BubbleId = $"tool-call-{toolId}",
                            Name = $"🔧 {toolName}",
                            Role = Role.Tool,
                            Content = $"Calling `{toolName}` with arguments:\n```json\n{lastMsg.Value.Content}\n```",
                        });

                        if (folderToolCalls.TryGetValue(toolName, out var toolFunc))
                        {
                            // Add the assistant's function call message to history
                            chatMessages.Add(lastMsg.Value);

                            var result = await toolFunc(lastMsg.Value.Content, ctx.CancellationToken);

                            // Emit a bubble for the tool result — BubbleNode will display and persist it.
                            streamHandle.Bubble(new BubbleEvent
                            {
                                BubbleId = $"tool-result-{toolId}",
                                Name = $"🔧 {toolName} Result",
                                Role = Role.Tool,
                                Content = result,
                            });

                            chatMessages.Add(new LangChainMessage(
                                Content: result,
                                Role: MessageRole.FunctionResult,
                                FunctionName: toolId));
                            request = new LangChainChatRequest { Messages = chatMessages };
                            continue;
                        }
                    }

                    // Final assistant message
                    if (!string.IsNullOrEmpty(lastMsg?.Content) && string.IsNullOrEmpty(streamHandle.Content))
                    {
                        streamHandle.Write(lastMsg.Value.Content);
                        fullContent = lastMsg.Value.Content;
                    }

                    if (!string.IsNullOrEmpty(lastMsg?.ReasoningContent))
                    {
                        fullReasoning = lastMsg.Value.ReasoningContent;
                    }

                    break;
                }

                streamHandle.Finish();
                await ctx.StreamAsync("node_done", new { nodeId = Entity?.Id, content = streamHandle.Content, reasoning = fullReasoning });
            }
            catch (Exception ex)
            {
                streamHandle.Write($"[Error: {ex.Message}]");
                streamHandle.Finish();
                await ctx.StreamAsync("node_error", new { nodeId = Entity?.Id, error = ex.Message });
                throw;
            }
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }

        private static Dictionary<string, Func<string, CancellationToken, Task<string>>> RegisterFolderTools(OpenAiChatModel model, List<Path> folderPaths)
        {
            var baseFolders = folderPaths
                .Select(p => p?.Value)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Cast<string>()
                .ToList();

            if (baseFolders.Count == 0) return new Dictionary<string, Func<string, CancellationToken, Task<string>>>();

            var tools = new List<OpenAI.Tool>
            {
                new OpenAI.Tool(new OpenAI.Function(
                    name: "list_files",
                    description: "List all files and directories in a folder. Use empty path for root.",
                    parameters: JsonSerializer.SerializeToNode(new
                    {
                        type = "object",
                        properties = new { path = new { type = "string", description = "Relative sub-path. Leave empty for root." } },
                        required = new string[] { }
                    })
                )),
                new OpenAI.Tool(new OpenAI.Function(
                    name: "read_file",
                    description: "Read the content of a file.",
                    parameters: JsonSerializer.SerializeToNode(new
                    {
                        type = "object",
                        properties = new { path = new { type = "string", description = "File path relative to the folder." } },
                        required = new[] { "path" }
                    })
                )),
                new OpenAI.Tool(new OpenAI.Function(
                    name: "write_file",
                    description: "Write content to a file. Creates parent directories if needed.",
                    parameters: JsonSerializer.SerializeToNode(new
                    {
                        type = "object",
                        properties = new
                        {
                            path = new { type = "string", description = "File path relative to the folder." },
                            content = new { type = "string", description = "Content to write." }
                        },
                        required = new[] { "path", "content" }
                    })
                ))
            };

            var calls = new Dictionary<string, Func<string, CancellationToken, Task<string>>>
            {
                ["list_files"] = async (argsJson, ct) =>
                {
                    try
                    {
                        var args = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(argsJson);
                        var subPath = args?.GetValueOrDefault("path").GetString() ?? "";
                        var target = string.IsNullOrEmpty(subPath) ? baseFolders[0] : System.IO.Path.Combine(baseFolders[0], subPath);

                        if (!System.IO.Directory.Exists(target))
                            return JsonSerializer.Serialize(new { error = "Directory not found" }, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

                        var dirs = System.IO.Directory.GetDirectories(target).Select(d => System.IO.Path.GetFileName(d) + "/").ToList();
                        var files = System.IO.Directory.GetFiles(target).Select(f => System.IO.Path.GetFileName(f)).ToList();
                        dirs.AddRange(files);
                        return JsonSerializer.Serialize(dirs, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                    }
                    catch (Exception ex)
                    {
                        return JsonSerializer.Serialize(new { error = ex.Message }, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                    }
                },
                ["read_file"] = async (argsJson, ct) =>
                {
                    try
                    {
                        var args = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(argsJson);
                        var filePath = args?.GetValueOrDefault("path").GetString() ?? "";

                        string? fullPath = ResolveFilePath(baseFolders, filePath);
                        if (fullPath == null || !System.IO.File.Exists(fullPath))
                            return "File not found";

                        return await System.IO.File.ReadAllTextAsync(fullPath, ct);
                    }
                    catch (Exception ex)
                    {
                        return JsonSerializer.Serialize(new { error = ex.Message }, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                    }
                },
                ["write_file"] = async (argsJson, ct) =>
                {
                    try
                    {
                        var args = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(argsJson);
                        var filePath = args?.GetValueOrDefault("path").GetString() ?? "";
                        var content = args?.GetValueOrDefault("content").GetString() ?? "";

                        var fullPath = System.IO.Path.Combine(baseFolders[0], filePath);
                        var dir = System.IO.Path.GetDirectoryName(fullPath);
                        if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
                            System.IO.Directory.CreateDirectory(dir);

                        await System.IO.File.WriteAllTextAsync(fullPath, content, ct);
                        return JsonSerializer.Serialize(new { status = "written", path = filePath }, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                    }
                    catch (Exception ex)
                    {
                        return JsonSerializer.Serialize(new { error = ex.Message }, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                    }
                }
            };

            model.AddGlobalTools(tools, calls);
            return calls;
        }

        private static string? ResolveFilePath(List<string> baseFolders, string filePath)
        {
            if (System.IO.File.Exists(filePath))
                return filePath;

            foreach (var baseFolder in baseFolders)
            {
                var combined = System.IO.Path.Combine(baseFolder, filePath);
                if (System.IO.File.Exists(combined))
                    return combined;
            }

            return null;
        }
    }
}
