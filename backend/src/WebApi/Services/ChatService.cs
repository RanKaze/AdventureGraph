using System.Text.Json;
using WebApi.Models;
using WebApi.Services.Project;
using CharacterData = AdventureGraph.Shared.Models.Character.Character;
using CharacterNodeData = AdventureGraph.Shared.Models.Character.CharacterNode;
using CharacterSvc = WebApi.Services.Character.CharacterService;
using Message = AdventureGraph.Shared.Models.Common.Message;

namespace WebApi.Services;

public delegate Task SseWriter(string type, object data, CancellationToken ct);

public class ChatService
{
    protected readonly ILogger Logger;
    protected readonly LLMClient Llm;
    protected readonly ToolService ToolService;
    protected readonly CharacterSvc CharacterService;

    public ChatService(
        ILogger logger,
        LLMClient llm,
        ToolService toolService,
        CharacterSvc characterService)
    {
        Logger = logger;
        Llm = llm;
        ToolService = toolService;
        CharacterService = characterService;
    }

    public async Task RunChatLoopAsync(
        ChatRequest req, ChatSession session, SseWriter sse,
        List<object> llmMessages, CharacterData? activeCharacter,
        string charDbId, string? childId, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            string fullContent = "";
            string fullReasoning = "";

            if (activeCharacter == null)
                throw new InvalidOperationException("No character configured for chat.");

            var result = await Llm.ChatOnce(
                activeCharacter, req.ProjectSettings, llmMessages,
                ct,
                onContentDelta: async (content, token) =>
                {
                    fullContent += content;
                    try { await sse("token", new { content }, token); } catch { }
                },
                onReasoningDelta: async (reasoning, token) =>
                {
                    fullReasoning += reasoning;
                    if (activeCharacter?.ShowThinking ?? true)
                        try { await sse("reasoning", new { content = reasoning }, token); } catch { }
                });

            if (!string.IsNullOrEmpty(fullContent) || !string.IsNullOrEmpty(fullReasoning))
            {
                await SaveAssistantMessage(req, childId, activeCharacter, charDbId, fullContent ?? "", fullReasoning ?? "");
                await sse("message_saved", new { role = "assistant", content = fullContent ?? "" }, ct);
            }

            var assistantMsg = BuildAssistantMessage(fullContent, fullReasoning, result.ToolCalls);

            var hasFinishConversation = result.ToolCalls.Any(tc => tc.Name == "finish_conversation");

            foreach (var tc in result.ToolCalls.Where(t => !string.IsNullOrEmpty(t.Id) && t.Name != "finish_conversation"))
            {
                await sse("tool_start", new { id = tc.Id, name = tc.Name, args = "" }, ct);
                await sse("tool_call", new { id = tc.Id, name = tc.Name, args = tc.Args }, ct);
            }
            llmMessages.Add(assistantMsg);

            if (hasFinishConversation)
            {
                if (childId != null)
                    await sse("project_updated", new { }, ct);
                await sse("assistant_done", new { }, ct);
                break;
            }

            if (!result.ToolCalls.Any(tc => !string.IsNullOrEmpty(tc.Name) && tc.Name != "finish_conversation"))
            {
                await sse("assistant_done", new { }, ct);
                break;
            }

            try
            {
                await ExecuteTools(req, session, sse, llmMessages, activeCharacter, childId, result.ToolCalls, ct);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Tool execution error");
            }
        }
    }

    protected virtual Task SaveAssistantMessage(ChatRequest req, string? childId, CharacterData? activeCharacter, string charDbId, string content, string reasoning)
    {
        if (!string.IsNullOrEmpty(charDbId))
            return CharacterService.AppendMessage(charDbId, "assistant", content, reasoning);
        return Task.CompletedTask;
    }

    public static CharacterNodeData CreateMemoryNode(CharacterData character, string userMessage)
    {
        var nodeId = Guid.NewGuid().ToString("N").Substring(0, 8);
        character.Nodes ??= new Dictionary<string, CharacterNodeData>();

        var currentNodeId = GetRootNodeId(character);
        var node = new CharacterNodeData
        {
            Id = nodeId,
            ParentId = currentNodeId,
            Label = nodeId,
            UserMessage = userMessage,
            Messages = new List<Message>(),
            CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
        character.Nodes[nodeId] = node;
        return node;
    }

    private static string? GetRootNodeId(CharacterData character)
    {
        if (character.Nodes == null || character.Nodes.Count == 0) return null;
        var root = character.Nodes.Values.FirstOrDefault(n => string.IsNullOrEmpty(n.ParentId));
        return root?.Id;
    }

    private static Dictionary<string, object> BuildAssistantMessage(string content, string reasoning, List<ToolCallInfo> toolCalls)
    {
        var msg = new Dictionary<string, object> { ["role"] = "assistant" };
        if (!string.IsNullOrEmpty(content)) msg["content"] = content;
        if (!string.IsNullOrEmpty(reasoning)) msg["reasoning_content"] = reasoning;

        var list = new List<object>();
        foreach (var tc in toolCalls.Where(t => !string.IsNullOrEmpty(t.Id)))
        {
            list.Add(new Dictionary<string, object>
            {
                ["id"] = tc.Id, ["type"] = "function",
                ["function"] = new Dictionary<string, object> { ["name"] = tc.Name, ["arguments"] = tc.Args }
            });
        }
        if (list.Count > 0) msg["tool_calls"] = list;
        return msg;
    }

    private async Task ExecuteTools(
        ChatRequest req, ChatSession session, SseWriter sse, List<object> llmMessages,
        CharacterData? activeCharacter, string? childId,
        List<ToolCallInfo> toolCalls, CancellationToken ct)
    {
        foreach (var tc in toolCalls)
        {
            if (string.IsNullOrEmpty(tc.Name) || tc.Name == "finish_conversation") continue;

            var argsDict = string.IsNullOrEmpty(tc.Args)
                ? new Dictionary<string, object>()
                : JsonSerializer.Deserialize<Dictionary<string, object>>(tc.Args) ?? new Dictionary<string, object>();

            string toolResult;
            switch (tc.Name)
            {
                case "list_files":
                    var subPath = argsDict.GetValueOrDefault("path")?.ToString() ?? "";
                    toolResult = "[Tools disabled: ProjectFolder removed]";
                    await NotifyToolResult(req, childId, activeCharacter, $"[Listing files: {subPath}]\n{toolResult}", sse, ct);
                    break;

                case "read_file":
                    var filePath = argsDict.GetValueOrDefault("path")?.ToString() ?? "";
                    toolResult = "[Tools disabled: ProjectFolder removed]";
                    await NotifyToolResult(req, childId, activeCharacter, $"[Viewing file: {filePath}]\n{toolResult}", sse, ct);
                    break;

                case "write_file":
                    var wPath = argsDict.GetValueOrDefault("path")?.ToString() ?? "";
                    var wContent = argsDict.GetValueOrDefault("content")?.ToString() ?? "";
                    toolResult = "[Tools disabled: ProjectFolder removed]";
                    break;

                case "present_options":
                    var question = argsDict.GetValueOrDefault("question")?.ToString() ?? "";
                    var optionsList = new List<string>();
                    if (argsDict.TryGetValue("options", out var optsObj) && optsObj?.ToString() is { } optsStr)
                        try { optionsList = JsonSerializer.Deserialize<List<string>>(optsStr) ?? new List<string>(); } catch { }
                    session.WaitingForInput = true;
                    session.InputTcs = new TaskCompletionSource<string>();
                    await sse("need_input", new { question, options = optionsList }, ct);
                    string userSelection;
                    try { userSelection = await session.InputTcs.Task.WaitAsync(TimeSpan.FromMinutes(10), ct); }
                    catch { userSelection = "cancelled"; }
                    session.WaitingForInput = false;
                    toolResult = $"User selected: \"{userSelection}\"";
                    await NotifyToolResult(req, childId, activeCharacter, $"[User selection: {question}]\n{toolResult}", sse, ct);
                    break;

                case "wait_for_selection":
                    toolResult = session.WaitingForInput ? "Still waiting for user input..." : "User has not made a selection yet.";
                    break;

                case "set_ai_name":
                    var aiName = argsDict.GetValueOrDefault("name")?.ToString() ?? "";
                    await HandleSetAiName(req, aiName);
                    await sse("ai_name_set", new { name = aiName }, ct);
                    toolResult = $"AI name set to \"{aiName}\"";
                    break;

                default:
                    toolResult = $"Unknown tool: {tc.Name}";
                    break;
            }

            llmMessages.Add(new Dictionary<string, object>
            {
                ["role"] = "tool", ["tool_call_id"] = tc.Id, ["content"] = toolResult
            });
        }
    }

    private async Task NotifyToolResult(ChatRequest req, string? childId, CharacterData? activeCharacter, string msg, SseWriter sse, CancellationToken ct)
    {
        if (childId != null && !string.IsNullOrEmpty(req.ProjectName))
        {
            var ps = GetProjectService();
            if (ps != null)
                await ps.AppendMessage(req.ProjectName, childId, "assistant", msg, characterId: activeCharacter?.Id);
        }
        await sse("streaming_clear", new { }, ct);
        await sse("message_saved", new { role = "assistant", content = msg }, ct);
    }

    protected virtual ProjectService? GetProjectService() => null;

    protected virtual Task HandleSetAiName(ChatRequest req, string name) => Task.CompletedTask;

    public static List<object> BuildMessages(List<object> contextMessages, string? systemPrompt, CharacterData? activeCharacter = null, string? anchorNodeId = null)
    {
        var messages = new List<object>();
        var effectiveSystemPrompt = activeCharacter?.SystemPrompt ?? systemPrompt;
        if (!string.IsNullOrEmpty(effectiveSystemPrompt))
            messages.Add(new { role = "system", content = effectiveSystemPrompt });

        if (activeCharacter != null && !string.IsNullOrEmpty(activeCharacter.Prompt))
            messages.Add(new { role = "system", content = activeCharacter.Prompt });

        if (activeCharacter?.Nodes != null)
        {
            var memoryStartId = anchorNodeId ?? GetRootNodeId(activeCharacter);
            if (!string.IsNullOrEmpty(memoryStartId))
            {
                var chain = new List<CharacterNodeData>();
                var currentId = memoryStartId;
                var visited = new HashSet<string>();
                while (!string.IsNullOrEmpty(currentId) && activeCharacter.Nodes.ContainsKey(currentId) && visited.Add(currentId))
                {
                    chain.Add(activeCharacter.Nodes[currentId]);
                    currentId = activeCharacter.Nodes[currentId].ParentId;
                }
                chain.Reverse();

                var totalMessages = 0;
                foreach (var node in chain)
                {
                    if (!string.IsNullOrEmpty(node.UserMessage)) totalMessages++;
                    totalMessages += node.Messages.Count;
                }

                var skip = Math.Max(0, totalMessages - 30);
                foreach (var node in chain)
                {
                    if (!string.IsNullOrEmpty(node.UserMessage))
                    {
                        if (skip > 0) { skip--; }
                        else { messages.Add(new { role = "user", content = node.UserMessage }); }
                    }
                    foreach (var mem in node.Messages)
                    {
                        if (skip > 0) { skip--; continue; }
                        messages.Add(new { role = mem.Role, content = mem.Content });
                    }
                }
            }
        }
        else
        {
            foreach (var msg in contextMessages)
            {
                var dict = JsonSerializer.Deserialize<Dictionary<string, object>>(
                    JsonSerializer.Serialize(msg, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
                if (dict == null) continue;
                dict.Remove("id");
                dict.Remove("blocks");
                if (dict.ContainsKey("reasoning") && dict["reasoning"] == null) dict.Remove("reasoning");
                if (dict.ContainsKey("tool_calls") && string.IsNullOrEmpty(dict.GetValueOrDefault("content")?.ToString()))
                    dict.Remove("content");
                messages.Add(dict);
            }
        }
        return messages;
    }
}
